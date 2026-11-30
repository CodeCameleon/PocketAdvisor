#!/usr/bin/env python3
"""Security gate for the Trivy vulnerability report of one container image.

The gate turns a finished scan into one of three decisions, and exits with the
matching code, so the CI job can tell them apart:

    0  PASS   the report is complete and no finding is blocking under the policy
    1  BLOCK  the report is complete and at least one finding is blocking
    2  ERROR  no trustworthy decision can be made

A missing or unreadable report is never treated as "no findings". The policy
(.github/security-policy.json) decides which severities block and how old the
vulnerability database may be, and lists the accepted exceptions. An exception
only applies to one vulnerability of one package version in one image, and it
expires at a fixed moment: from that moment on it is an ERROR, so an expired or
stale exception cannot be overlooked.

The script only uses the Python standard library.
"""

from __future__ import annotations

import argparse
import json
import sys
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone
from pathlib import Path
from typing import Any

PASS = 0
BLOCK = 1
ERROR = 2

STATUS_NAMES = {PASS: "PASS", BLOCK: "BLOCK", ERROR: "ERROR"}

SEVERITIES = ("CRITICAL", "HIGH", "MEDIUM", "LOW", "UNKNOWN")

POLICY_FIELDS = {"description", "block_severities", "max_db_age_hours", "exceptions"}

EXCEPTION_FIELDS = (
    "artifact",
    "vulnerability_id",
    "package",
    "installed_version",
    "reason",
    "evidence",
    "owner",
    "approved_by",
    "expires_at",
    "review_condition",
)

# Tolerated clock difference between the database publisher and the runner.
CLOCK_SKEW = timedelta(minutes=5)


class GateError(Exception):
    """The input does not allow a trustworthy decision (ERROR)."""


@dataclass(frozen=True)
class SecurityException:
    artifact: str
    vulnerability_id: str
    package: str
    installed_version: str
    reason: str
    evidence: str
    owner: str
    approved_by: str
    expires_at: datetime
    review_condition: str

    @property
    def key(self) -> tuple[str, str, str, str]:
        return (self.artifact, self.vulnerability_id, self.package, self.installed_version)


@dataclass(frozen=True)
class Policy:
    block_severities: tuple[str, ...]
    max_db_age_hours: float
    exceptions: tuple[SecurityException, ...]


@dataclass(frozen=True)
class Finding:
    target: str
    vulnerability_id: str
    package: str
    installed_version: str
    severity: str
    fixed_version: str | None

    def exception_key(self, artifact: str) -> tuple[str, str, str, str]:
        return (artifact, self.vulnerability_id, self.package, self.installed_version)


@dataclass(frozen=True)
class ScannerInfo:
    version: str
    db_updated_at: datetime


@dataclass(frozen=True)
class ReportInfo:
    image_id: str
    os_family: str
    os_name: str
    eosl: bool
    findings: tuple[Finding, ...]


@dataclass
class Decision:
    status: int
    artifact: str
    evaluated_at: datetime
    error: str | None = None
    scanner: ScannerInfo | None = None
    report: ReportInfo | None = None
    block_severities: tuple[str, ...] = ()
    blocking: list[Finding] = field(default_factory=list)
    accepted: list[tuple[Finding, SecurityException]] = field(default_factory=list)
    unused_exceptions: list[SecurityException] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)

    @property
    def status_name(self) -> str:
        return STATUS_NAMES[self.status]


# ---------------------------------------------------------------------------
# Input helpers
# ---------------------------------------------------------------------------


def load_json(path: Path, description: str) -> Any:
    try:
        text = path.read_text(encoding="utf-8")
    except OSError as exc:
        raise GateError(f"The {description} ({path}) cannot be read: {exc.strerror or exc}.") from exc
    try:
        return json.loads(text)
    except json.JSONDecodeError as exc:
        raise GateError(f"The {description} ({path}) is not valid JSON: {exc}.") from exc


def parse_timestamp(value: Any, description: str) -> datetime:
    """Parses an ISO 8601 timestamp that must carry an explicit UTC offset."""
    if not isinstance(value, str) or not value.strip():
        raise GateError(f"{description} is missing or not a string.")
    try:
        parsed = datetime.fromisoformat(value)
    except ValueError as exc:
        raise GateError(f"{description} is not an ISO 8601 timestamp: {value!r}.") from exc
    if parsed.tzinfo is None or parsed.utcoffset() is None:
        raise GateError(f"{description} has no UTC offset, so it is ambiguous: {value!r}.")
    return parsed.astimezone(timezone.utc)


def require_text(container: dict[str, Any], key: str, description: str) -> str:
    value = container.get(key)
    if not isinstance(value, str) or not value.strip():
        raise GateError(f"{description}: '{key}' is missing or empty.")
    return value


# ---------------------------------------------------------------------------
# Policy
# ---------------------------------------------------------------------------


def parse_policy(data: Any, now: datetime) -> Policy:
    if not isinstance(data, dict):
        raise GateError("The policy must be a JSON object.")

    unknown = sorted(set(data) - POLICY_FIELDS)
    if unknown:
        raise GateError(f"The policy contains unknown fields: {', '.join(unknown)}.")

    severities = data.get("block_severities")
    if (
        not isinstance(severities, list)
        or not severities
        or not all(isinstance(item, str) for item in severities)
    ):
        raise GateError("The policy field 'block_severities' must be a non-empty list of strings.")
    invalid = sorted(set(severities) - set(SEVERITIES))
    if invalid:
        raise GateError(f"The policy lists unknown severities: {', '.join(invalid)}.")
    if len(set(severities)) != len(severities):
        raise GateError("The policy field 'block_severities' contains duplicates.")

    max_age = data.get("max_db_age_hours")
    if isinstance(max_age, bool) or not isinstance(max_age, (int, float)) or max_age <= 0:
        raise GateError("The policy field 'max_db_age_hours' must be a positive number.")

    raw_exceptions = data.get("exceptions")
    if not isinstance(raw_exceptions, list):
        raise GateError("The policy field 'exceptions' must be a list (it may be empty).")

    exceptions: list[SecurityException] = []
    seen: set[tuple[str, str, str, str]] = set()
    for index, raw in enumerate(raw_exceptions):
        exception = parse_exception(raw, index, now)
        if exception.key in seen:
            raise GateError(
                f"Exception #{index} duplicates an earlier exception for "
                f"{exception.vulnerability_id} in {exception.package} {exception.installed_version} "
                f"({exception.artifact})."
            )
        seen.add(exception.key)
        exceptions.append(exception)

    return Policy(
        block_severities=tuple(severities),
        max_db_age_hours=float(max_age),
        exceptions=tuple(exceptions),
    )


def parse_exception(raw: Any, index: int, now: datetime) -> SecurityException:
    description = f"Exception #{index}"
    if not isinstance(raw, dict):
        raise GateError(f"{description} must be a JSON object.")

    unknown = sorted(set(raw) - set(EXCEPTION_FIELDS))
    if unknown:
        raise GateError(f"{description} contains unknown fields: {', '.join(unknown)}.")

    values = {name: require_text(raw, name, description) for name in EXCEPTION_FIELDS}
    expires_at = parse_timestamp(values["expires_at"], f"{description} 'expires_at'")

    # The expiry moment itself is no longer covered: the exception is valid while now < expires_at.
    if now >= expires_at:
        raise GateError(
            f"{description} for {values['vulnerability_id']} in {values['package']} "
            f"({values['artifact']}) expired at {expires_at.isoformat()}. Fix the finding, or renew "
            f"the exception with a new review, or remove it if the finding is gone."
        )

    values["expires_at"] = expires_at
    return SecurityException(**values)


# ---------------------------------------------------------------------------
# Scanner metadata and report
# ---------------------------------------------------------------------------


def parse_scanner(data: Any, now: datetime, max_age_hours: float) -> ScannerInfo:
    if not isinstance(data, dict):
        raise GateError("The scanner metadata must be a JSON object (output of 'trivy version --format json').")

    version = require_text(data, "Version", "The scanner metadata")

    database = data.get("VulnerabilityDB")
    if not isinstance(database, dict):
        raise GateError(
            "The scanner metadata has no vulnerability database information, "
            "so the database was not downloaded and the scan cannot be trusted."
        )

    updated_at = parse_timestamp(database.get("UpdatedAt"), "The vulnerability database 'UpdatedAt'")
    if updated_at > now + CLOCK_SKEW:
        raise GateError(f"The vulnerability database claims to be from the future ({updated_at.isoformat()}).")

    age = now - updated_at
    if age > timedelta(hours=max_age_hours):
        hours = age.total_seconds() / 3600
        raise GateError(
            f"The vulnerability database is {hours:.1f} hours old, more than the "
            f"{max_age_hours:g} hours the policy allows, so recent advisories may be missing."
        )

    return ScannerInfo(version=version, db_updated_at=updated_at)


def parse_report(data: Any, expected_target: str, expected_image_id: str) -> ReportInfo:
    if not isinstance(data, dict):
        raise GateError("The vulnerability report must be a JSON object.")

    if data.get("SchemaVersion") != 2:
        raise GateError(f"Unsupported report schema version: {data.get('SchemaVersion')!r} (expected 2).")

    artifact_name = data.get("ArtifactName")
    if artifact_name != expected_target:
        raise GateError(
            f"The report belongs to {artifact_name!r}, not to the expected {expected_target!r}."
        )

    if data.get("ArtifactType") != "container_image":
        raise GateError(f"The report is not about a container image (type {data.get('ArtifactType')!r}).")

    metadata = data.get("Metadata")
    if not isinstance(metadata, dict):
        raise GateError("The report has no 'Metadata' object.")

    image_id = metadata.get("ImageID")
    if image_id != expected_image_id:
        raise GateError(
            f"The scanned image ID {image_id!r} does not match the image ID {expected_image_id!r} "
            "of the built artifact, so the report is not about this artifact."
        )

    os_info = metadata.get("OS")
    if not isinstance(os_info, dict) or not isinstance(os_info.get("Family"), str) or not os_info["Family"]:
        raise GateError(
            "The operating system of the image was not detected, so its OS packages were not "
            "scanned. An incomplete scan is not a clean scan."
        )

    results = data.get("Results")
    if not isinstance(results, list):
        raise GateError("The report has no 'Results' list, so it is incomplete.")

    if not any(isinstance(result, dict) and result.get("Class") == "os-pkgs" for result in results):
        raise GateError("The report has no OS package result, so the OS packages were not scanned.")

    findings: list[Finding] = []
    for result_index, result in enumerate(results):
        if not isinstance(result, dict):
            raise GateError(f"Result #{result_index} is not a JSON object.")
        target = require_text(result, "Target", f"Result #{result_index}")
        vulnerabilities = result.get("Vulnerabilities")
        if vulnerabilities is None:
            continue
        if not isinstance(vulnerabilities, list):
            raise GateError(f"Result #{result_index} ({target}) has a 'Vulnerabilities' field that is not a list.")
        for vuln_index, vulnerability in enumerate(vulnerabilities):
            findings.append(parse_finding(vulnerability, target, result_index, vuln_index))

    return ReportInfo(
        image_id=image_id,
        os_family=os_info["Family"],
        os_name=str(os_info.get("Name", "")),
        eosl=os_info.get("EOSL") is True,
        findings=tuple(findings),
    )


def parse_finding(raw: Any, target: str, result_index: int, vuln_index: int) -> Finding:
    description = f"Finding #{vuln_index} of result #{result_index} ({target})"
    if not isinstance(raw, dict):
        raise GateError(f"{description} is not a JSON object.")

    severity = raw.get("Severity")
    if severity not in SEVERITIES:
        raise GateError(f"{description} has an unknown severity: {severity!r}.")

    fixed = raw.get("FixedVersion")
    return Finding(
        target=target,
        vulnerability_id=require_text(raw, "VulnerabilityID", description),
        package=require_text(raw, "PkgName", description),
        installed_version=require_text(raw, "InstalledVersion", description),
        severity=severity,
        fixed_version=fixed if isinstance(fixed, str) and fixed else None,
    )


# ---------------------------------------------------------------------------
# Decision
# ---------------------------------------------------------------------------


def evaluate(
    policy: Policy,
    scanner: ScannerInfo,
    report: ReportInfo,
    artifact: str,
    now: datetime,
) -> Decision:
    decision = Decision(
        status=PASS,
        artifact=artifact,
        evaluated_at=now,
        scanner=scanner,
        report=report,
        block_severities=policy.block_severities,
    )

    applicable = {exception.key: exception for exception in policy.exceptions if exception.artifact == artifact}
    used: set[tuple[str, str, str, str]] = set()

    for finding in report.findings:
        if finding.severity not in policy.block_severities:
            continue
        key = finding.exception_key(artifact)
        exception = applicable.get(key)
        if exception is None:
            decision.blocking.append(finding)
        else:
            decision.accepted.append((finding, exception))
            used.add(key)

    decision.unused_exceptions = [exception for key, exception in applicable.items() if key not in used]
    for exception in decision.unused_exceptions:
        decision.warnings.append(
            f"The exception for {exception.vulnerability_id} in {exception.package} "
            f"{exception.installed_version} matched no finding. Remove it if the finding is gone."
        )
    if report.eosl:
        decision.warnings.append(
            f"The base image OS ({report.os_family} {report.os_name}) is end of life, so it no "
            "longer receives security fixes."
        )

    if decision.blocking:
        decision.status = BLOCK
    return decision


def severity_counts(findings: tuple[Finding, ...]) -> dict[str, int]:
    counts = {severity: 0 for severity in SEVERITIES}
    for finding in findings:
        counts[finding.severity] += 1
    return counts


def decide(args: argparse.Namespace, now: datetime) -> Decision:
    try:
        policy = parse_policy(load_json(Path(args.policy), "policy"), now)
        scanner = parse_scanner(load_json(Path(args.scanner), "scanner metadata"), now, policy.max_db_age_hours)
        report = parse_report(
            load_json(Path(args.report), "vulnerability report"),
            args.expected_target,
            args.expected_image_id,
        )
    except GateError as exc:
        return Decision(status=ERROR, artifact=args.artifact, evaluated_at=now, error=str(exc))
    return evaluate(policy, scanner, report, args.artifact, now)


# ---------------------------------------------------------------------------
# Output
# ---------------------------------------------------------------------------


def finding_to_dict(finding: Finding) -> dict[str, Any]:
    return {
        "target": finding.target,
        "vulnerability_id": finding.vulnerability_id,
        "package": finding.package,
        "installed_version": finding.installed_version,
        "severity": finding.severity,
        "fixed_version": finding.fixed_version,
    }


def decision_to_dict(decision: Decision) -> dict[str, Any]:
    result: dict[str, Any] = {
        "status": decision.status_name,
        "exit_code": decision.status,
        "artifact": decision.artifact,
        "evaluated_at": decision.evaluated_at.isoformat(),
        "error": decision.error,
    }
    if decision.scanner is not None:
        result["scanner"] = {
            "version": decision.scanner.version,
            "vulnerability_db_updated_at": decision.scanner.db_updated_at.isoformat(),
        }
    if decision.report is not None:
        result["image"] = {
            "image_id": decision.report.image_id,
            "os": f"{decision.report.os_family} {decision.report.os_name}".strip(),
            "end_of_life": decision.report.eosl,
        }
        result["severity_counts"] = severity_counts(decision.report.findings)
        result["block_severities"] = list(decision.block_severities)
        result["blocking"] = [finding_to_dict(finding) for finding in decision.blocking]
        result["accepted"] = [
            {
                **finding_to_dict(finding),
                "exception_owner": exception.owner,
                "exception_expires_at": exception.expires_at.isoformat(),
            }
            for finding, exception in decision.accepted
        ]
        result["warnings"] = decision.warnings
    return result


def render_markdown(decision: Decision) -> str:
    lines = [f"### Security gate: {decision.artifact} — {decision.status_name}", ""]

    if decision.status == ERROR:
        lines += [f"No trustworthy decision could be made: {decision.error}", ""]
        return "\n".join(lines) + "\n"

    assert decision.report is not None and decision.scanner is not None
    counts = severity_counts(decision.report.findings)
    lines += [
        f"- Image ID: `{decision.report.image_id}`",
        f"- OS: {decision.report.os_family} {decision.report.os_name}".rstrip(),
        f"- Scanner: Trivy {decision.scanner.version}, vulnerability database from "
        f"{decision.scanner.db_updated_at.isoformat()}",
        f"- Blocking severities: {', '.join(decision.block_severities)}",
        "- Findings by severity: " + ", ".join(f"{name} {count}" for name, count in counts.items()),
        f"- Blocking: {len(decision.blocking)}, accepted by exception: {len(decision.accepted)}",
        "",
    ]

    if decision.blocking:
        lines += [
            "| Target | Package | Installed | Vulnerability | Severity | Fixed in |",
            "|---|---|---|---|---|---|",
        ]
        for finding in decision.blocking:
            lines.append(
                f"| {finding.target} | {finding.package} | {finding.installed_version} | "
                f"{finding.vulnerability_id} | {finding.severity} | {finding.fixed_version or 'no fix yet'} |"
            )
        lines.append("")

    if decision.accepted:
        lines += ["Accepted by exception:", ""]
        for finding, exception in decision.accepted:
            lines.append(
                f"- {finding.vulnerability_id} in {finding.package} {finding.installed_version} "
                f"(owner {exception.owner}, expires {exception.expires_at.isoformat()})"
            )
        lines.append("")

    for warning in decision.warnings:
        lines.append(f"> Warning: {warning}")
    if decision.warnings:
        lines.append("")

    return "\n".join(lines) + "\n"


def parse_arguments(argv: list[str] | None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--report", required=True, help="Trivy JSON vulnerability report of the image")
    parser.add_argument("--scanner", required=True, help="Output of 'trivy version --format json' after the scan")
    parser.add_argument("--policy", required=True, help="Security policy JSON file")
    parser.add_argument("--artifact", required=True, help="Image name the exceptions refer to, e.g. pocketadvisor-api")
    parser.add_argument("--expected-target", required=True, help="ArtifactName the report must have (the scanned tar path)")
    parser.add_argument("--expected-image-id", required=True, help="Image ID (sha256:...) of the built artifact")
    parser.add_argument("--decision", help="Write the decision as JSON to this file")
    parser.add_argument("--summary", help="Append the decision as Markdown to this file (e.g. $GITHUB_STEP_SUMMARY)")
    return parser.parse_args(argv)


def main(argv: list[str] | None = None, now: datetime | None = None) -> int:
    args = parse_arguments(argv)
    now = (now or datetime.now(timezone.utc)).astimezone(timezone.utc)

    decision = decide(args, now)
    markdown = render_markdown(decision)

    # Writing the evidence must not change the decision: a failed write is reported,
    # and turns a PASS into an ERROR, but never turns a BLOCK or ERROR into a PASS.
    write_failed = False
    if args.decision:
        try:
            Path(args.decision).write_text(json.dumps(decision_to_dict(decision), indent=2) + "\n", encoding="utf-8")
        except OSError as exc:
            print(f"Could not write the decision file: {exc}", file=sys.stderr)
            write_failed = True
    if args.summary:
        try:
            with open(args.summary, "a", encoding="utf-8") as summary:
                summary.write(markdown)
        except OSError as exc:
            print(f"Could not write the summary: {exc}", file=sys.stderr)
            write_failed = True

    print(markdown, end="")
    if write_failed and decision.status == PASS:
        return ERROR
    return decision.status


if __name__ == "__main__":
    sys.exit(main())
