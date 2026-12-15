import tempfile
import unittest
from pathlib import Path
from measure_coverage import merge_reports, summarize, violations


class CoverageTests(unittest.TestCase):
    def test_merge_reports_overlapping_roots_counts_each_line_once(self):
        sources = {"src/Engine/Engine.csproj", "src/Engine/File.cs"}
        with tempfile.TemporaryDirectory() as folder:
            paths = []
            for index, path in enumerate(["src/Engine/File.cs", "Engine/File.cs", "File.cs"]):
                report = Path(folder) / f"{index}.xml"
                report.write_text(f"""
                    <coverage><package name="Engine"><class filename="{path}"><lines>
                    <line number="1" hits="{index}" branch="True" condition-coverage="50% (1/2)" />
                    <line number="2" hits="0" /></lines></class></package></coverage>
                """, encoding="utf-8")
                paths.append(report)
            rows = merge_reports(paths + paths, sources)
            actual = summarize(rows["Engine"].values())
            self.assertEqual({"lines": 2, "lineHits": 1, "branches": 2, "branchHits": 1}, actual)

    def test_violations_regression_or_missing_module_fails(self):
        actual = {"Module": summarize([(1, 1, 2), (0, 0, 0)])}
        self.assertEqual([], violations(actual, {"Module": {"line": 50, "branch": 50}}))
        self.assertEqual(3, len(violations(actual, {"Module": {"line": 51, "branch": 51}, "Missing": {}})))

    def test_merge_reports_no_reports_fails(self):
        with self.assertRaisesRegex(ValueError, "No production"):
            merge_reports([], set())
