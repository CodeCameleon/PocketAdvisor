#!/usr/bin/env python3
"""Consistency check of the observability configuration (README section 8.4).

The dashboards, the Prometheus rules and the runbooks are written in different files, so a renamed
recording rule or a moved runbook section would only show up as an empty panel or a dead link when
someone needs them. This check fails the build instead, when:

    - a dashboard is not valid JSON, has no uid, or shares its uid with another dashboard,
    - a panel, a query or an annotation uses a data source that is not provisioned,
    - a query or an annotation uses a pocketadvisor:... series that no recording rule records,
    - a runbook link (of an alert or of a dashboard) points to a section that
      Documentation/OBSERVABILITY.md does not have.

Exit codes: 0 when everything agrees, 1 with the list of the problems otherwise.
The script only uses the Python standard library.
"""

from __future__ import annotations

import json
import re
import sys
from collections.abc import Iterator
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[2]
RULES = ROOT / "deploy" / "observability" / "prometheus" / "rules" / "pocketadvisor.rules.yml"
DASHBOARDS = ROOT / "deploy" / "observability" / "grafana" / "dashboards"
DATASOURCES = ROOT / "deploy" / "observability" / "grafana" / "provisioning" / "datasources" / "datasources.yml"
DOCUMENTATION = ROOT / "Documentation" / "OBSERVABILITY.md"

RECORD = re.compile(r"^\s*-\s*record:\s*(\S+)\s*$", re.MULTILINE)
SERIES = re.compile(r"\bpocketadvisor:[a-z0-9_]+:[a-z0-9_]+\b")
DATASOURCE_UID = re.compile(r"^\s*uid:\s*(\S+)\s*$", re.MULTILINE)
DOCUMENT_LINK = re.compile(r"OBSERVABILITY\.md#([A-Za-z0-9_-]+)")
HEADING = re.compile(r"^#{1,6}\s+(.+?)\s*$", re.MULTILINE)

# Grafana's own data sources, which need no provisioning.
BUILT_IN_DATASOURCES = {"-- Grafana --", "-- Dashboard --", "-- Mixed --"}


def anchor(heading: str) -> str:
    """Returns the anchor GitHub gives a Markdown heading."""
    text = re.sub(r"[^\w\- ]", "", heading.strip().lower())
    return text.replace(" ", "-")


def walk_panels(panels: list[dict[str, Any]]) -> Iterator[dict[str, Any]]:
    """Yields every panel, including the panels of collapsed rows."""
    for panel in panels:
        yield panel
        yield from walk_panels(panel.get("panels", []))


def datasource_uid(item: dict[str, Any]) -> str | None:
    """Returns the uid of the data source of a panel, query or annotation, if it names one."""
    datasource = item.get("datasource")
    if isinstance(datasource, dict):
        return datasource.get("uid")
    return None


def check(rules: str, dashboards: dict[str, str], datasources: set[str], documentation: str) -> list[str]:
    """Returns the problems found; an empty list means everything agrees."""
    problems: list[str] = []
    recorded = set(RECORD.findall(rules))
    anchors = {anchor(heading) for heading in HEADING.findall(documentation)}
    known_datasources = datasources | BUILT_IN_DATASOURCES

    for link in DOCUMENT_LINK.findall(rules):
        if link not in anchors:
            problems.append(f"rules: the runbook link #{link} has no section in Documentation/OBSERVABILITY.md")

    uids: dict[str, str] = {}
    for name, text in sorted(dashboards.items()):
        try:
            dashboard = json.loads(text)
        except json.JSONDecodeError as error:
            problems.append(f"{name}: not valid JSON ({error})")
            continue

        uid = dashboard.get("uid")
        if not uid:
            problems.append(f"{name}: the dashboard has no uid")
        elif uid in uids:
            problems.append(f"{name}: the uid {uid} is also used by {uids[uid]}")
        else:
            uids[uid] = name

        for link in DOCUMENT_LINK.findall(text):
            if link not in anchors:
                problems.append(f"{name}: the link #{link} has no section in Documentation/OBSERVABILITY.md")

        items: list[tuple[str, dict[str, Any]]] = []
        for panel in walk_panels(dashboard.get("panels", [])):
            title = panel.get("title") or panel.get("type", "panel")
            items.append((f"panel '{title}'", panel))
            items.extend((f"panel '{title}'", target) for target in panel.get("targets", []))
        for annotation in dashboard.get("annotations", {}).get("list", []):
            items.append((f"annotation '{annotation.get('name')}'", annotation))
        for variable in dashboard.get("templating", {}).get("list", []):
            items.append((f"variable '{variable.get('name')}'", variable))

        for where, item in items:
            uid_of_datasource = datasource_uid(item)
            if uid_of_datasource is not None and uid_of_datasource not in known_datasources:
                problems.append(f"{name}: {where} uses the data source {uid_of_datasource}, which is not provisioned")
            for series in SERIES.findall(str(item.get("expr", ""))):
                if series not in recorded:
                    problems.append(f"{name}: {where} queries {series}, which no recording rule records")

    return problems


def main() -> int:
    dashboards = {path.name: path.read_text(encoding="utf-8") for path in sorted(DASHBOARDS.glob("*.json"))}
    if not dashboards:
        print(f"No dashboard found in {DASHBOARDS}.", file=sys.stderr)
        return 1

    problems = check(
        RULES.read_text(encoding="utf-8"),
        dashboards,
        set(DATASOURCE_UID.findall(DATASOURCES.read_text(encoding="utf-8"))),
        DOCUMENTATION.read_text(encoding="utf-8"),
    )

    for problem in problems:
        print(problem, file=sys.stderr)
    if problems:
        return 1

    print(f"{len(dashboards)} dashboards agree with the rules, the data sources and the runbooks.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
