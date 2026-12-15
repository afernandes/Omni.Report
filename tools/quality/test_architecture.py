import unittest
from architecture import check_graph


class ArchitectureTests(unittest.TestCase):
    def test_check_graph_cycle_reports_path(self):
        with self.assertRaisesRegex(ValueError, "Dependency cycle: .*A.*B"):
            check_graph({"A": {"B"}, "B": {"C"}, "C": {"A"}})

    def test_check_graph_transitive_test_dependency_rejected(self):
        with self.assertRaisesRegex(ValueError, "non-production"):
            check_graph({"src/A": {"src/B"}, "src/B": {"tests/C"}, "tests/C": set()})

    def test_check_graph_unknown_reference_rejected(self):
        with self.assertRaisesRegex(ValueError, "outside the solution"):
            check_graph({"src/A": {"src/Missing"}})

    def test_check_graph_host_indirect_exporter_rejected(self):
        with self.assertRaisesRegex(ValueError, "optional"):
            check_graph({"src/Reporting.Hosting.AspNetCore.csproj": {"src/B"},
                         "src/B": {"src/Reporting.Output.Pdf.csproj"}, "src/Reporting.Output.Pdf.csproj": set()})

    def test_check_graph_test_to_sample_allowed(self):
        graph = {"tests/A": {"samples/B"}, "samples/B": {"src/C"}, "src/C": set()}
        self.assertEqual({"samples/B", "src/C"}, check_graph(graph)["tests/A"])
