"""Unit tests of the security gate with synthetic reports.

The fixtures are hand-made, so these tests prove that the gate logic accepts,
blocks and errors as the policy says (positive and negative controls). They say
nothing about the vulnerabilities of a real image: that is the job of the live
scan in the CI workflow.
"""

from __future__ import annotations

import contextlib
import copy
import io
import json
import sys
import tempfile
import unittest
from datetime import datetime, timedelta, timezone
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import security_gate as gate  # noqa: E402

NOW = datetime(2026, 11, 27, 12, 0, tzinfo=timezone.utc)
ARTIFACT = "pocketadvisor-api"
TARGET = "dist/pocketadvisor-api.tar"
IMAGE_ID = "sha256:" + "a" * 64


def make_vulnerability(
    vulnerability_id: str = "CVE-2026-0001",
    package: str = "libexample",
    installed: str = "1.0.0",
    severity: str = "HIGH",
    fixed: str | None = "1.0.1",
) -> dict:
    vulnerability = {
        "VulnerabilityID": vulnerability_id,
        "PkgName": package,
        "InstalledVersion": installed,
        "Severity": severity,
    }
    if fixed is not None:
        vulnerability["FixedVersion"] = fixed
    return vulnerability


def make_report(*vulnerabilities: dict) -> dict:
    os_result: dict = {"Target": f"{TARGET} (debian 13.2)", "Class": "os-pkgs", "Type": "debian"}
    if vulnerabilities:
        os_result["Vulnerabilities"] = list(vulnerabilities)
    return {
        "SchemaVersion": 2,
        "ArtifactName": TARGET,
        "ArtifactType": "container_image",
        "Metadata": {"OS": {"Family": "debian", "Name": "13.2"}, "ImageID": IMAGE_ID},
        "Results": [os_result, {"Target": "app/PocketAdvisor.WebApplication.deps.json", "Class": "lang-pkgs", "Type": "dotnet-core"}],
    }


def make_scanner(updated_at: datetime = NOW - timedelta(hours=3)) -> dict:
    return {
        "Version": "0.76.2",
        "VulnerabilityDB": {
            "Version": 2,
            "UpdatedAt": updated_at.isoformat().replace("+00:00", "Z"),
            "NextUpdate": (updated_at + timedelta(hours=24)).isoformat().replace("+00:00", "Z"),
        },
    }


def make_exception(**overrides: str) -> dict:
    exception = {
        "artifact": ARTIFACT,
        "vulnerability_id": "CVE-2026-0001",
        "package": "libexample",
        "installed_version": "1.0.0",
        "reason": "The vulnerable parser is not reachable from the application.",
        "evidence": "The application never calls the affected function (see issue #1).",
        "owner": "Adam",
        "approved_by": "Adam",
        "expires_at": "2026-12-31T23:59:59+01:00",
        "review_condition": "Remove when the base image ships 1.0.1.",
    }
    exception.update(overrides)
    return exception


def make_policy(*exceptions: dict, **overrides) -> dict:
    policy = {"block_severities": ["CRITICAL", "HIGH"], "max_db_age_hours": 24, "exceptions": list(exceptions)}
    policy.update(overrides)
    return policy


class GateRunner:
    """Writes the inputs into a temporary directory and runs the gate's main()."""

    def __init__(self, test: unittest.TestCase):
        self.directory = Path(tempfile.mkdtemp())
        test.addCleanup(self._cleanup)

    def _cleanup(self) -> None:
        for path in self.directory.iterdir():
            path.unlink()
        self.directory.rmdir()

    def write(self, name: str, content) -> Path:
        path = self.directory / name
        path.write_text(content if isinstance(content, str) else json.dumps(content), encoding="utf-8")
        return path

    def run(
        self,
        report=None,
        scanner=None,
        policy=None,
        *,
        expected_target: str = TARGET,
        expected_image_id: str = IMAGE_ID,
        now: datetime = NOW,
        skip: tuple[str, ...] = (),
    ) -> tuple[int, dict]:
        inputs = {
            "report.json": make_report() if report is None else report,
            "scanner.json": make_scanner() if scanner is None else scanner,
            "policy.json": make_policy() if policy is None else policy,
        }
        for name, content in inputs.items():
            if name not in skip:
                self.write(name, content)
        decision_path = self.directory / "decision.json"
        summary_path = self.directory / "summary.md"
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            code = gate.main(
                [
                    "--report", str(self.directory / "report.json"),
                    "--scanner", str(self.directory / "scanner.json"),
                    "--policy", str(self.directory / "policy.json"),
                    "--artifact", ARTIFACT,
                    "--expected-target", expected_target,
                    "--expected-image-id", expected_image_id,
                    "--decision", str(decision_path),
                    "--summary", str(summary_path),
                ],
                now=now,
            )
        decision = json.loads(decision_path.read_text(encoding="utf-8"))
        self.summary = summary_path.read_text(encoding="utf-8")
        return code, decision


class DecisionTests(unittest.TestCase):
    def setUp(self) -> None:
        self.gate = GateRunner(self)

    def test_clean_report_passes(self):
        code, decision = self.gate.run()
        self.assertEqual(code, gate.PASS)
        self.assertEqual(decision["status"], "PASS")
        self.assertEqual(decision["blocking"], [])

    def test_blocking_severities_block(self):
        for severity in ("CRITICAL", "HIGH"):
            with self.subTest(severity=severity):
                code, decision = self.gate.run(report=make_report(make_vulnerability(severity=severity)))
                self.assertEqual(code, gate.BLOCK)
                self.assertEqual(decision["blocking"][0]["severity"], severity)

    def test_lower_severities_are_reported_but_pass(self):
        report = make_report(
            make_vulnerability("CVE-2026-0002", severity="MEDIUM"),
            make_vulnerability("CVE-2026-0003", severity="LOW"),
            make_vulnerability("CVE-2026-0004", severity="UNKNOWN"),
        )
        code, decision = self.gate.run(report=report)
        self.assertEqual(code, gate.PASS)
        self.assertEqual(decision["severity_counts"]["MEDIUM"], 1)
        self.assertEqual(decision["severity_counts"]["UNKNOWN"], 1)

    def test_unfixed_blocking_finding_still_blocks(self):
        code, decision = self.gate.run(report=make_report(make_vulnerability(fixed=None)))
        self.assertEqual(code, gate.BLOCK)
        self.assertIsNone(decision["blocking"][0]["fixed_version"])
        self.assertIn("no fix yet", self.gate.summary)

    def test_policy_controls_the_blocking_severities(self):
        report = make_report(make_vulnerability(severity="MEDIUM"))
        code, _ = self.gate.run(report=report, policy=make_policy(block_severities=["CRITICAL", "HIGH", "MEDIUM"]))
        self.assertEqual(code, gate.BLOCK)


class ExceptionTests(unittest.TestCase):
    def setUp(self) -> None:
        self.gate = GateRunner(self)
        self.report = make_report(make_vulnerability())

    def test_matching_exception_accepts_the_finding(self):
        code, decision = self.gate.run(report=self.report, policy=make_policy(make_exception()))
        self.assertEqual(code, gate.PASS)
        self.assertEqual(len(decision["accepted"]), 1)
        self.assertEqual(decision["accepted"][0]["exception_owner"], "Adam")

    def test_exception_only_matches_the_exact_finding(self):
        for field, value in (
            ("artifact", "pocketadvisor-web"),
            ("vulnerability_id", "CVE-2026-9999"),
            ("package", "libother"),
            ("installed_version", "1.0.0-r1"),
        ):
            with self.subTest(field=field):
                code, decision = self.gate.run(report=self.report, policy=make_policy(make_exception(**{field: value})))
                self.assertEqual(code, gate.BLOCK)
                self.assertEqual(decision["accepted"], [])

    def test_exception_is_valid_until_just_before_it_expires(self):
        expires = "2026-11-27T13:00:00+01:00"  # 12:00 UTC, the same moment as NOW
        code, _ = self.gate.run(
            report=self.report,
            policy=make_policy(make_exception(expires_at=expires)),
            now=NOW - timedelta(seconds=1),
        )
        self.assertEqual(code, gate.PASS)

    def test_exception_is_expired_at_its_expiry_moment(self):
        expires = "2026-11-27T13:00:00+01:00"
        code, decision = self.gate.run(report=self.report, policy=make_policy(make_exception(expires_at=expires)))
        self.assertEqual(code, gate.ERROR)
        self.assertIn("expired", decision["error"])

    def test_expired_exception_is_an_error_even_if_its_finding_is_gone(self):
        code, _ = self.gate.run(policy=make_policy(make_exception(expires_at="2026-01-01T00:00:00Z")))
        self.assertEqual(code, gate.ERROR)

    def test_exception_without_utc_offset_is_an_error(self):
        code, decision = self.gate.run(policy=make_policy(make_exception(expires_at="2026-12-31T23:59:59")))
        self.assertEqual(code, gate.ERROR)
        self.assertIn("UTC offset", decision["error"])

    def test_exception_with_missing_or_empty_field_is_an_error(self):
        incomplete = make_exception()
        del incomplete["approved_by"]
        for exception in (incomplete, make_exception(reason="  ")):
            with self.subTest(exception=exception):
                code, _ = self.gate.run(report=self.report, policy=make_policy(exception))
                self.assertEqual(code, gate.ERROR)

    def test_exception_with_unknown_field_is_an_error(self):
        exception = make_exception()
        exception["package_pattern"] = "*"
        code, decision = self.gate.run(report=self.report, policy=make_policy(exception))
        self.assertEqual(code, gate.ERROR)
        self.assertIn("unknown fields", decision["error"])

    def test_duplicate_exception_is_an_error(self):
        code, _ = self.gate.run(report=self.report, policy=make_policy(make_exception(), make_exception()))
        self.assertEqual(code, gate.ERROR)

    def test_unused_exception_is_a_warning(self):
        code, decision = self.gate.run(policy=make_policy(make_exception()))
        self.assertEqual(code, gate.PASS)
        self.assertTrue(any("matched no finding" in warning for warning in decision["warnings"]))


class InputErrorTests(unittest.TestCase):
    def setUp(self) -> None:
        self.gate = GateRunner(self)

    def assert_error(self, expected_text: str, **kwargs) -> None:
        code, decision = self.gate.run(**kwargs)
        self.assertEqual(code, gate.ERROR)
        self.assertEqual(decision["status"], "ERROR")
        self.assertIn(expected_text, decision["error"])

    def test_missing_report_is_an_error(self):
        self.assert_error("cannot be read", skip=("report.json",))

    def test_invalid_json_report_is_an_error(self):
        self.assert_error("not valid JSON", report="{ not json")

    def test_report_without_results_is_an_error(self):
        report = make_report()
        del report["Results"]
        self.assert_error("no 'Results' list", report=report)

    def test_report_without_os_packages_is_an_error(self):
        report = make_report()
        report["Results"] = [result for result in report["Results"] if result["Class"] != "os-pkgs"]
        self.assert_error("no OS package result", report=report)

    def test_report_without_detected_os_is_an_error(self):
        report = make_report()
        del report["Metadata"]["OS"]
        self.assert_error("was not detected", report=report)

    def test_report_for_another_target_is_an_error(self):
        self.assert_error("not to the expected", expected_target="dist/pocketadvisor-web.tar")

    def test_report_for_another_image_id_is_an_error(self):
        self.assert_error("does not match", expected_image_id="sha256:" + "b" * 64)

    def test_unsupported_schema_version_is_an_error(self):
        report = make_report()
        report["SchemaVersion"] = 1
        self.assert_error("schema version", report=report)

    def test_finding_with_unknown_severity_is_an_error(self):
        self.assert_error("unknown severity", report=make_report(make_vulnerability(severity="SEVERE")))

    def test_finding_without_package_name_is_an_error(self):
        vulnerability = make_vulnerability()
        del vulnerability["PkgName"]
        self.assert_error("'PkgName' is missing", report=make_report(vulnerability))

    def test_missing_database_metadata_is_an_error(self):
        self.assert_error("no vulnerability database", scanner={"Version": "0.76.2"})

    def test_stale_database_is_an_error(self):
        self.assert_error("hours old", scanner=make_scanner(updated_at=NOW - timedelta(hours=25)))

    def test_database_from_the_future_is_an_error(self):
        self.assert_error("from the future", scanner=make_scanner(updated_at=NOW + timedelta(hours=1)))

    def test_invalid_policy_is_an_error(self):
        for policy, text in (
            (make_policy(block_severities=[]), "block_severities"),
            (make_policy(block_severities=["HIGH", "SEVERE"]), "unknown severities"),
            (make_policy(max_db_age_hours=0), "max_db_age_hours"),
            (make_policy(max_db_age_hours=True), "max_db_age_hours"),
            ({**make_policy(), "block_severity": ["HIGH"]}, "unknown fields"),
            ({"block_severities": ["HIGH"], "max_db_age_hours": 24}, "'exceptions'"),
        ):
            with self.subTest(text=text):
                self.assert_error(text, policy=policy)


class CommittedPolicyTests(unittest.TestCase):
    """The policy file in the repository must itself be valid."""

    def test_repository_policy_is_valid(self):
        policy_path = Path(__file__).resolve().parent.parent / "security-policy.json"
        policy = gate.parse_policy(json.loads(policy_path.read_text(encoding="utf-8")), datetime.now(timezone.utc))
        self.assertIn("CRITICAL", policy.block_severities)
        self.assertIn("HIGH", policy.block_severities)


class OutputTests(unittest.TestCase):
    def test_decision_does_not_share_state_between_runs(self):
        report = make_report(make_vulnerability())
        original = copy.deepcopy(report)
        GateRunner(self).run(report=report)
        self.assertEqual(report, original)

    def test_summary_names_the_blocking_finding(self):
        runner = GateRunner(self)
        runner.run(report=make_report(make_vulnerability()))
        self.assertIn("CVE-2026-0001", runner.summary)
        self.assertIn("BLOCK", runner.summary)


if __name__ == "__main__":
    unittest.main()
