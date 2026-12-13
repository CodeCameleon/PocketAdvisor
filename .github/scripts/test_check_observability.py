"""Unit tests of the observability consistency check with synthetic files.

Each negative case breaks one link between the dashboards, the rules and the runbooks, so these
tests prove that the check notices it. The last test runs the check on the files of the repository.
"""

from __future__ import annotations

import json
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import check_observability as check  # noqa: E402

RULES = """
groups:
  - name: example
    rules:
      - record: pocketadvisor:http_requests:rate5m
        expr: sum(rate(http_server_request_duration_seconds_count[5m]))
      - alert: Example
        expr: pocketadvisor:http_requests:rate5m > 1
        annotations:
          runbook_url: https://github.com/CodeCameleon/PocketAdvisor/blob/main/Documentation/OBSERVABILITY.md#example
"""

DOCUMENTATION = "# Observability\n\n## 7. Alerts and runbooks\n\n### Example\n"

DATASOURCES = {"prometheus", "loki"}


def dashboard(expr: str = "pocketadvisor:http_requests:rate5m", uid: str = "example",
              datasource: str = "prometheus", link: str = "7-alerts-and-runbooks") -> str:
    """Returns a dashboard with one row, one panel inside it, and a link to the documentation."""
    return json.dumps({
        "uid": uid,
        "links": [{"url": f"https://example.test/Documentation/OBSERVABILITY.md#{link}"}],
        "panels": [{
            "type": "row",
            "title": "Row",
            "panels": [{
                "type": "timeseries",
                "title": "Traffic",
                "datasource": {"type": "prometheus", "uid": datasource},
                "targets": [{"refId": "A", "datasource": {"uid": datasource}, "expr": expr}],
            }],
        }],
    })


class CheckTests(unittest.TestCase):
    def test_consistent_files_have_no_problem(self) -> None:
        self.assertEqual(check.check(RULES, {"a.json": dashboard()}, DATASOURCES, DOCUMENTATION), [])

    def test_a_query_of_a_series_that_no_rule_records_is_reported(self) -> None:
        problems = check.check(
            RULES, {"a.json": dashboard("pocketadvisor:http_requests:rate1m")}, DATASOURCES, DOCUMENTATION
        )
        self.assertEqual(len(problems), 1)
        self.assertIn("pocketadvisor:http_requests:rate1m", problems[0])

    def test_a_data_source_that_is_not_provisioned_is_reported(self) -> None:
        problems = check.check(RULES, {"a.json": dashboard(datasource="tempo")}, DATASOURCES, DOCUMENTATION)
        self.assertTrue(problems)
        self.assertTrue(all("tempo" in problem for problem in problems))

    def test_a_runbook_link_without_a_section_is_reported(self) -> None:
        problems = check.check(RULES, {"a.json": dashboard()}, DATASOURCES, "# Observability\n")
        self.assertTrue(any("#example" in problem for problem in problems))
        self.assertTrue(any("#7-alerts-and-runbooks" in problem for problem in problems))

    def test_two_dashboards_with_the_same_uid_are_reported(self) -> None:
        problems = check.check(
            RULES, {"a.json": dashboard(), "b.json": dashboard()}, DATASOURCES, DOCUMENTATION
        )
        self.assertEqual(problems, ["b.json: the uid example is also used by a.json"])

    def test_a_dashboard_that_is_not_json_is_reported(self) -> None:
        problems = check.check(RULES, {"a.json": "{"}, DATASOURCES, DOCUMENTATION)
        self.assertEqual(len(problems), 1)
        self.assertIn("not valid JSON", problems[0])

    def test_the_anchor_is_the_one_github_generates(self) -> None:
        self.assertEqual(check.anchor("7. Alerts and runbooks"), "7-alerts-and-runbooks")
        self.assertEqual(check.anchor("PocketAdvisorApiScrapeFailing"), "pocketadvisorapiscrapefailing")

    def test_the_files_of_the_repository_agree(self) -> None:
        self.assertEqual(check.main(), 0)


if __name__ == "__main__":
    unittest.main()
