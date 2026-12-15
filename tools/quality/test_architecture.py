import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

from architecture import check_android_package, check_drawing_packages, check_graph


class ArchitectureTests(unittest.TestCase):
    def test_android_package_rejects_portable_stub(self):
        with tempfile.TemporaryDirectory() as folder:
            with ZipFile(Path(folder) / "AndersonN.Omni.Report.Printing.Android.1.0.0.nupkg", "w") as package:
                package.writestr("lib/net10.0/Reporting.Printing.Android.dll", b"")
            with self.assertRaisesRegex(ValueError, "Android implementation"):
                check_android_package(Path(folder))

    def test_check_graph_adapters_reject_indirect_pagination(self):
        for name in ("Output.Pdf", "Printing.WindowsSpooler", "Printing.EscPos", "Printing.Android"):
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, "document boundary"):
                check_graph({
                    f"src/Reporting.{name}.csproj": {"src/Reporting.Output.Custom.csproj"},
                    "src/Reporting.Output.Custom.csproj": {"src/Reporting.Layout.csproj"},
                    "src/Reporting.Layout.csproj": set(),
                })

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

    def test_check_graph_drawing_stack_accepts_only_shared_dependencies(self):
        graph = {
            "src/Reporting.Drawing.csproj": set(),
            "src/Reporting.Core.csproj": {"src/Reporting.Drawing.csproj"},
            "src/Reporting.Canvas.csproj": {"src/Reporting.Drawing.csproj"},
            "src/Reporting.Document.csproj": {"src/Reporting.Canvas.csproj"},
            "src/Reporting.Rendering.Skia.csproj": {"src/Reporting.Canvas.csproj"},
            "src/Reporting.Rendering.Gdi.csproj": {"src/Reporting.Canvas.csproj"},
            "samples/Reporting.Samples.Minimal.csproj": {"src/Reporting.Rendering.Skia.csproj"},
        }
        self.assertEqual(3, len(check_graph(graph)["samples/Reporting.Samples.Minimal.csproj"]))
        for project in graph:
            target = "src/Reporting.Layout.csproj" if "Core" in project or "Drawing" in project else "src/Reporting.Core.csproj"
            invalid = {**graph, "src/Reporting.Layout.csproj": set(), project: graph[project] | {target}}
            with self.subTest(project=project), self.assertRaisesRegex(ValueError, "drawing boundary"):
                check_graph(invalid)

    def test_check_drawing_packages_engine_in_canvas_rejected(self):
        with tempfile.TemporaryDirectory() as folder:
            with ZipFile(Path(folder) / "AndersonN.Omni.Report.Canvas.1.0.0.nupkg", "w") as package:
                package.writestr("Canvas.nuspec", """
                    <package xmlns="urn:nuget"><metadata><id>AndersonN.Omni.Report.Canvas</id>
                      <dependencies><group targetFramework="net10.0">
                        <dependency id="AndersonN.Omni.Report.Drawing" />
                        <dependency id="AndersonN.Omni.Report.Core" />
                      </group></dependencies>
                    </metadata></package>""")
            with self.assertRaisesRegex(ValueError, "Canvas package dependencies"):
                check_drawing_packages(Path(folder))
