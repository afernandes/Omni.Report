import tempfile
import unittest
from pathlib import Path

from check_results import verify


class ResultTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.results = Path(folder.name)
        self.solution = self.results / "Test.slnx"
        self.solution.write_text(
            '<Solution><Project Path="tests/Engine.Tests.csproj" />'
            '<Project Path="tests/Reporting.DataSources.Integration.Tests.csproj" /></Solution>',
            encoding="utf-8")

    def write_result(self, project, outcome):
        (self.results / f"{project}.trx").write_text(f"""
            <TestRun xmlns="urn:trx">
              <ResultSummary outcome="Completed" />
              <UnitTest storage="{project}.dll" id="1" />
              <UnitTestResult testId="1" outcome="{outcome}" testName="Probe" />
            </TestRun>""", encoding="utf-8")

    def test_verify_missing_project_rejected(self):
        self.write_result("Engine.Tests", "Passed")
        with self.assertRaisesRegex(ValueError, "Missing results"):
            verify(self.results, solution=self.solution)

    def test_verify_database_skip_requires_explicit_exemption(self):
        self.write_result("Engine.Tests", "Passed")
        self.write_result("Reporting.DataSources.Integration.Tests", "NotExecuted")
        with self.assertRaisesRegex(ValueError, "Unexpected result"):
            verify(self.results, solution=self.solution)
        verify(self.results, True, self.solution)

    def test_verify_unexpected_skip_or_failure_rejected(self):
        for outcome in ("NotExecuted", "Failed"):
            with self.subTest(outcome=outcome):
                self.write_result("Engine.Tests", outcome)
                with self.assertRaisesRegex(ValueError, "Unexpected result"):
                    verify(self.results, True, self.solution)
