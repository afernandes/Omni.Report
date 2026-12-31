"""Check repository boundaries before restoring any application projects."""
from graphlib import CycleError, TopologicalSorter
from pathlib import Path
import argparse
from zipfile import ZipFile
import hashlib
import json
import subprocess
import xml.etree.ElementTree as ET


# All reachable Omni.Report projects, including transitive references.
DRAWING_BOUNDARIES = {
    "Reporting.Drawing": set(),
    "Reporting.Output": {"Reporting.Document", "Reporting.Canvas", "Reporting.Drawing"},
    "Reporting.Printing": {"Reporting.Document", "Reporting.Canvas", "Reporting.Drawing"},
    "Reporting.Core": {"Reporting.Drawing"},
    "Reporting.Document": {"Reporting.Drawing", "Reporting.Canvas"},
    "Reporting.Canvas": {"Reporting.Drawing"},
    "Reporting.Rendering.Skia": {"Reporting.Drawing", "Reporting.Canvas"},
    "Reporting.Rendering.Gdi": {"Reporting.Drawing", "Reporting.Canvas"},
    "Reporting.Samples.Minimal": {
        "Reporting.Drawing", "Reporting.Canvas", "Reporting.Rendering.Skia", "Reporting.Rendering.Gdi"
    },
}


def check_graph(graph):
    for source, targets in graph.items():
        unknown = targets.difference(graph)
        if unknown:
            raise ValueError(f"{source} references projects outside the solution: {sorted(unknown)}")
    try:
        ordered = tuple(TopologicalSorter(graph).static_order())
    except CycleError as error:
        raise ValueError("Dependency cycle: " + " -> ".join(error.args[1])) from error

    reachable = {}
    for source in ordered:
        dependencies = set(graph[source])
        for target in graph[source]:
            dependencies.update(reachable[target])
        reachable[source] = dependencies
        name = Path(source).stem
        names = {Path(path).stem for path in dependencies}
        if name in DRAWING_BOUNDARIES:
            forbidden = names - DRAWING_BOUNDARIES[name]
            if forbidden:
                raise ValueError(f"{name} exceeds its drawing boundary: {sorted(forbidden)}")
        if not source.startswith("src/"):
            continue
        invalid = sorted(path for path in dependencies if not path.startswith("src/"))
        if invalid:
            raise ValueError(f"Production project {source} depends on non-production projects: {invalid}")
        if name.startswith(("Reporting.Output.", "Reporting.Printing.")):
            shared = {"Reporting.Document", "Reporting.Canvas", "Reporting.Drawing",
                      "Reporting.Rendering.Skia", "Reporting.Rendering.Gdi", "Reporting.Output", "Reporting.Printing"}
            forbidden = {item for item in names if item not in shared and not item.startswith("Reporting.Output.")}
            if forbidden:
                raise ValueError(f"{name} exceeds its document boundary: {sorted(forbidden)}")
        if "Reporting.Serialization.Rdl" in names:
            raise ValueError(f"RDL must remain an optional extension in {source}")
        if name == "Reporting.Layout":
            if any(path.startswith(("src/Blazor/", "src/Output/", "src/Printing/")) for path in dependencies):
                raise ValueError(f"{source} cannot depend on UI, output or printing")
        if name == "Reporting.Hosting.AspNetCore" and any(n.startswith("Reporting.Output.") for n in names):
            raise ValueError(f"Concrete exporters must be optional in {source}")
        if name in {"Reporting.Designer.Blazor", "Reporting.Viewer.Blazor"}:
            for item in names:
                if item.startswith("Reporting.DataSources.") or item in {"Reporting.Output.Excel", "Reporting.Output.Docx"}:
                    raise ValueError(f"{source} cannot require {item}")
    return reachable


def solution_graph(root):
    paths = [node.attrib["Path"].replace("\\", "/") for node in ET.parse(root / "OmniReport.slnx").iter("Project")]
    if len(paths) != len(set(paths)) or not paths:
        raise ValueError("Missing or duplicate solution projects")
    graph = {}
    for path in paths:
        project = root / path
        targets = set()
        for node in ET.parse(project).iter("ProjectReference"):
            for reference in node.get("Include", "").split(";"):
                if reference:
                    target = project.parent / reference.replace("\\", "/")
                    targets.add(target.resolve().relative_to(root).as_posix())
        graph[path] = targets
    return graph


def check_drawing_packages(folder):
    """Check the dependencies consumers receive, including references injected by MSBuild."""
    prefix = "AndersonN.Omni.Report."
    expected = {
        "Drawing": set(),
        "Document": {prefix + "Canvas"},
        "Canvas": {prefix + "Drawing"},
        "Core": {prefix + "Drawing"},
        "Rendering.Skia": {prefix + "Canvas", "SkiaSharp", "SkiaSharp.NativeAssets.Linux"},
        "Rendering.Gdi": {prefix + "Canvas", "System.Drawing.Common"},
    }
    expected.update({
        "Output": {prefix + "Document"},
        "Printing": {prefix + "Document"},
        "Printing.WindowsSpooler": {prefix + "Printing", prefix + "Canvas", prefix + "Rendering.Gdi",
                                    "System.Drawing.Common"},
        "Printing.EscPos": {prefix + "Printing", prefix + "Canvas", prefix + "Rendering.Skia",
                            "SkiaSharp", "SkiaSharp.NativeAssets.Linux", "System.IO.Ports"},
    })
    for kind in ("Csv", "Json", "Markdown", "Xml"):
        expected["Output." + kind] = {prefix + "Output"}
    skia = {"SkiaSharp", "SkiaSharp.NativeAssets.Linux"}
    for kind in ("Pdf", "Svg", "Image"):
        expected["Output." + kind] = skia | {prefix + "Output", prefix + "Canvas", prefix + "Rendering.Skia"}
    expected["Output.Pdf"].update({"HarfBuzzSharp", "HarfBuzzSharp.NativeAssets.Linux"})
    expected["Output.Html"] = skia | {prefix + "Output", prefix + "Output.Svg"}
    expected["Output.Docx"] = skia | {prefix + "Output", prefix + "Output.Image", "DocumentFormat.OpenXml"}
    expected["Output.Excel"] = {prefix + "Output", "ClosedXML", "DocumentFormat.OpenXml"}
    expected["Output.All"] = {prefix + name for name in expected
                              if name.startswith("Output") and name != "Output.Image"} | skia | {
        "Microsoft.Extensions.DependencyInjection.Abstractions", "ClosedXML", "DocumentFormat.OpenXml",
        "HarfBuzzSharp", "HarfBuzzSharp.NativeAssets.Linux"}
    found = set()
    for path in folder.glob(prefix + "*.nupkg"):
        with ZipFile(path) as package:
            manifest, = [name for name in package.namelist() if name.endswith(".nuspec")]
            metadata = ET.fromstring(package.read(manifest)).find("{*}metadata")
            name = metadata.findtext("{*}id").removeprefix(prefix)
            if name not in expected:
                continue
            dependencies = {item.attrib["id"] for item in metadata.iterfind(".//{*}dependency")}
            if dependencies != expected[name]:
                raise ValueError(f"{name} package dependencies: {sorted(dependencies)} expected {sorted(expected[name])}")
            found.add(name)
    if found != set(expected):
        raise ValueError(f"Missing packages: {sorted(set(expected) - found)}")
    print(f"Verified {len(found)} drawing and report package manifests.")


def check_android_package(folder):
    prefix = "AndersonN.Omni.Report."
    path, = folder.glob(prefix + "Printing.Android.*.nupkg")
    with ZipFile(path) as package:
        driver, = [item for item in package.namelist() if item.endswith("/Reporting.Printing.Android.dll")]
        if not driver.startswith("lib/net10.0-android"):
            raise ValueError(f"Expected the Android implementation, found {driver}")
        manifest, = [name for name in package.namelist() if name.endswith(".nuspec")]
        metadata = ET.fromstring(package.read(manifest)).find("{*}metadata")
        names = {item.attrib["id"].removeprefix(prefix) for item in metadata.iterfind(".//{*}dependency")
                 if item.attrib["id"].startswith(prefix)}
        if names != {"Output", "Output.Pdf", "Printing"}:
            raise ValueError(f"Unexpected Android report dependencies: {sorted(names)}")
    print(f"Verified {driver} and its report dependencies.")


def check_fixtures(root):
    manifest = json.loads((root / "tests/Fixtures/sha256.json").read_text(encoding="utf-8"))
    files = {p.relative_to(root).as_posix() for p in (root / "tests/Fixtures").rglob("*")
             if p.is_file() and p.name != "sha256.json"}
    if not manifest or files != set(manifest):
        raise ValueError(f"Fixture manifest mismatch: {files.symmetric_difference(manifest)}")
    for path, expected in manifest.items():
        if hashlib.sha256((root / path).read_bytes()).hexdigest() != expected:
            raise ValueError(f"Fixture hash mismatch: {path}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--packages", type=Path)
    parser.add_argument("--android-packages", type=Path)
    options = parser.parse_args()
    if options.android_packages:
        check_android_package(options.android_packages)
    if options.packages:
        check_drawing_packages(options.packages)
    root = Path(__file__).resolve().parents[2]
    graph = solution_graph(root)
    tracked = set(subprocess.check_output(
        ["git", "ls-files", "src/*.csproj", "tests/*.csproj"], cwd=root, text=True).splitlines())
    omitted = tracked.difference(graph)
    if omitted:
        raise ValueError(f"Projects missing from solution: {sorted(omitted)}")
    check_graph(graph)
    check_fixtures(root)
    print(f"Verified {len(graph)} projects, {sum(map(len, graph.values()))} references and fixture hashes.")
