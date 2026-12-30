"""Validate a local NuGet feed using fresh consumers outside the repository."""
import argparse
import json
import os
import re
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory
import xml.etree.ElementTree as ET
from zipfile import ZipFile

from architecture import check_android_package, check_drawing_packages

PREFIX = "AndersonN.Omni.Report."
HERE = Path(__file__).resolve().parent
MINIMAL = HERE.parents[1] / "samples/Reporting.Samples.Minimal"
CANVAS = {"Canvas", "Drawing"}
DOCUMENT = CANVAS | {"Document"}
SKIA = CANVAS | {"Rendering.Skia"}
OUTPUT = DOCUMENT | {"Output"}
PRINTING = DOCUMENT | {"Printing"}
PDF = OUTPUT | SKIA | {"Output.Pdf"}
VIEWER = PDF | PRINTING | {"Viewer.Blazor", "Output.Svg", "Localization", "Core", "Layout",
                           "Barcode", "DataSources", "Expressions"}
ALL = PDF | {"Output." + name for name in "All Csv Docx Excel Html Image Json Markdown Svg Xml".split()}


def expected_packages(android):
    projects = ET.parse(HERE.parents[1] / "OmniReport.slnx").iter("Project")
    names = {Path(node.attrib["Path"]).stem.removeprefix("Reporting.") for node in projects
             if node.attrib["Path"].startswith("src/")}
    names.remove("Expressions.Lua.Worker")  # Standalone worker, not a NuGet library.
    names.discard("Output.Pdf.Protection")
    names.remove("Output.Pdf.Signing")  # Experimental, source-only until distribution is approved.
    if not android:
        names.remove("Printing.Android")
    return {PREFIX + name for name in names | {"Cli", "Templates"}}


def verify_feed(feed, version, android):
    """Require a single release and a closed set of same-version internal dependencies."""
    packages = {}
    for path in sorted(feed.glob("*.nupkg")):
        with ZipFile(path) as archive:
            manifest, = [n for n in archive.namelist() if n.endswith(".nuspec")]
            metadata = ET.fromstring(archive.read(manifest)).find("{*}metadata")
            name = metadata.findtext("{*}id")
            actual = metadata.findtext("{*}version")
            if not name.startswith(PREFIX) or name in packages or actual != version:
                raise ValueError(f"Unexpected or duplicate package {name} {actual}, expected version {version}")
            if "README.md" not in archive.namelist():
                raise ValueError(f"Missing README in {name}")
            if name != PREFIX + "Templates":
                with ZipFile(path.with_suffix(".snupkg")) as symbols:
                    if not any(entry.endswith(".pdb") for entry in symbols.namelist()):
                        raise ValueError(f"Missing symbols for {name}")
            if name == PREFIX + "Templates":
                project = ET.fromstring(archive.read("content/component-library/ReportComponentLibrary.csproj"))
                reference = project.find(f".//PackageReference[@Include='{PREFIX}CodeFirst']")
                if reference is None or reference.get("Version") != version:
                    raise ValueError("Component template must reference the candidate CodeFirst version")
            packages[name] = [(d.attrib["id"], d.attrib["version"]) for d in metadata.iterfind(".//{*}dependency")
                              if d.attrib["id"].startswith(PREFIX)]
    difference = set(packages) ^ expected_packages(android)
    if difference:
        raise ValueError(f"Package inventory mismatch: {sorted(difference)}")
    for owner, dependencies in packages.items():
        for name, constraint in dependencies:
            if name not in packages or constraint not in (version, f"[{version}]"):
                raise ValueError(f"Unresolved reference from {owner} to {name} {constraint}")
    check_drawing_packages(feed)
    if android:
        check_android_package(feed)
    print(f"Verified {len(packages)} packages at {version}.", flush=True)


def configure(root, feed, external):
    config = ET.Element("configuration")
    sources = ET.SubElement(config, "packageSources")
    ET.SubElement(sources, "clear")
    mapping = ET.SubElement(config, "packageSourceMapping")
    for key, value, pattern in [("candidate", str(feed), PREFIX + "*"), ("external", external, "*")]:
        ET.SubElement(sources, "add", key=key, value=value)
        source = ET.SubElement(mapping, "packageSource", key=key)
        ET.SubElement(source, "package", pattern=pattern)
    ET.ElementTree(config).write(root / "NuGet.Config", encoding="utf-8")
    for file in ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"):
        (root / file).write_text("<Project />", encoding="utf-8")


def verify_assets(assets, expected, version):
    libraries = json.loads(assets.read_text(encoding="utf-8-sig"))["libraries"]
    actual = {key for key in libraries if key.startswith(PREFIX)}
    wanted = {f"{PREFIX}{name}/{version}" for name in expected}
    if actual != wanted or any(item["type"] == "project" for item in libraries.values()):
        raise ValueError(f"Consumer dependency mismatch in {assets}: {sorted(actual ^ wanted)}")


def run(root, *args):
    subprocess.run(["dotnet", *args], cwd=root, check=True)


def build(root, version, name, expected, target="net10.0", minimal=False):
    folder = root / ("Minimal-" + target if minimal else name)
    folder.mkdir()
    android = target == "net10.0-android"
    project = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
    properties = ET.SubElement(project, "PropertyGroup")
    settings = {"TargetFramework": target, "ImplicitUsings": "enable", "Nullable": "enable",
                "OutputType": "Library" if android else "Exe", "TreatWarningsAsErrors": "true"}
    if android:
        settings["SupportedOSPlatformVersion"] = "26.0"
    for key, value in settings.items():
        ET.SubElement(properties, key).text = value
    items = ET.SubElement(project, "ItemGroup")
    if name == "Viewer.Blazor":
        ET.SubElement(items, "FrameworkReference", Include="Microsoft.AspNetCore.App")
    packages = [name]
    if minimal and target.endswith("-windows"):
        packages.append("Rendering.Gdi")
    for package in packages:
        ET.SubElement(items, "PackageReference", Include=PREFIX + package, Version=f"[{version}]")
    ET.ElementTree(project).write(folder / "Consumer.csproj", encoding="utf-8")
    if minimal or name == "Document":
        for source in ("DispatchNote.cs", "StockCountSheet.cs"):
            shutil.copy(MINIMAL / source, folder)
    if minimal and target.endswith("-windows"):
        shutil.copy(MINIMAL / "WindowsPrinter.cs", folder)
    shutil.copy(MINIMAL / "Program.cs" if minimal else HERE / "consumers" / (name + ".cs"), folder / "Program.cs")
    print(f"Checking {folder.name}", flush=True)
    run(folder, "restore", "--configfile", root / "NuGet.Config", "--packages", root / "cache", "-v:q")
    verify_assets(folder / "obj/project.assets.json", expected, version)
    output = folder / "published"
    run(folder, "build" if android else "publish", "-c", "Release", "--no-restore", "-o", output, "-v:q")
    if not android:
        actual = {path.stem.removeprefix("Reporting.") for path in output.glob("Reporting.*.dll")}
        if actual != expected:
            raise ValueError(f"Unexpected DLL set for {folder.name}: {sorted(actual ^ expected)}")
    return output / "Consumer.dll"


def verify_pdf(path, pages):
    content = path.read_bytes()
    if not content.startswith(b"%PDF-") or not content.rstrip().endswith(b"%%EOF"):
        raise ValueError(f"Invalid PDF: {path}")
    if len(re.findall(rb"/Type\s*/Page\b", content)) != pages:
        raise ValueError(f"Unexpected PDF page count: {path}")


def verify_template(root, feed, version):
    print("Checking component library and item templates", flush=True)
    package, = feed.glob(PREFIX + "Templates.*.nupkg")
    folder = root / "Components"
    folder.mkdir()
    # Use an isolated CLI home so the user's installed templates are untouched.
    env = dict(os.environ, DOTNET_CLI_HOME=str(root / "cli"), DOTNET_NOLOGO="true",
               NUGET_PACKAGES=str(root / "cache"))

    def instantiate(*args):
        subprocess.run(["dotnet", "new", *args], cwd=folder, env=env, check=True)

    instantiate("install", package)
    instantiate("omni-report-componentlib", "-n", "Components", "-o", ".",
                "--component-id", "test.status")
    instantiate("omni-report-component", "-n", "ReviewStamp", "--namespace", "Components",
                "--component-id", "test.review")
    run(folder, "restore", "--configfile", root / "NuGet.Config", "--packages", root / "cache", "-v:q")
    run(folder, "build", "-c", "Release", "--no-restore", "-v:q")
    libraries = json.loads((folder / "obj/project.assets.json").read_text(encoding="utf-8-sig"))["libraries"]
    if f"{PREFIX}CodeFirst/{version}" not in libraries:
        raise ValueError("Generated library resolved the wrong CodeFirst version")


def verify_barcode_consumers(root, version):
    run(root, build(root, version, "Barcode", {"Barcode"}))
    layout = DOCUMENT | {"Layout", "Core", "Barcode", "Expressions", "DataSources"}
    run(root, build(root, version, "Layout", layout))


def verify_consumers(root, version, android, print_pdf):
    verify_barcode_consumers(root, version)

    def consumer(name, expected, target="net10.0", minimal=False):
        return build(root, version, name, expected, target, minimal)

    document = root / "inventory.repdoc"
    orders = root / "orders.repdoc"
    run(root, consumer("Document", DOCUMENT), document, orders)
    with ZipFile(orders) as archive:
        manifest = json.loads(archive.read("manifest.json"))
        if (manifest["format"], manifest["version"], manifest["pageCount"]) != ("Omni.Report.Document", 4, 2):
            raise ValueError("Expected a two-page REPDOC v4 package")
        for page in range(2):
            operations = json.loads(archive.read(f"pages/{page:06d}.json"))["primitives"]
            if not any(isinstance(op, list) and len(op) == 45 and op[0]["$type"] == 2 for op in operations):
                raise ValueError("The independent Canvas consumer did not produce a 12-rectangle batch")
    run(root, consumer("Viewer.Blazor", VIEWER), orders)
    for name, expected in [("Output.Json", OUTPUT | {"Output.Json"}), ("Output.Pdf", PDF),
                           ("Printing.EscPos", PRINTING | SKIA | {"Printing.EscPos"}), ("Output.All", ALL)]:
        program = consumer(name, expected)
        pdf = root / "export.pdf"
        selected = root / "selected.pdf"
        proof = root / "rotated.pdf"
        run(root, program, document, *([pdf, selected, orders, proof] if name == "Output.Pdf" else []))
        if name == "Output.Pdf":
            verify_pdf(pdf, 2)
            verify_pdf(selected, 1)
            verify_pdf(proof, 1)
    modes = [("net10.0", SKIA)]
    if os.name == "nt":
        modes.append(("net10.0-windows", SKIA | {"Rendering.Gdi"}))
        spooler = consumer("Printing.WindowsSpooler", PRINTING | {"Rendering.Gdi", "Printing.WindowsSpooler"},
                           "net10.0-windows")
        printed = root / "print.pdf"
        run(root, spooler, document, *([printed] if print_pdf else []))
        if print_pdf:
            verify_pdf(printed, 2)
    for target, expected in modes:
        program = consumer("Rendering.Skia", expected, target, minimal=True)
        for mode in ([], ["direct"]):
            pdf = root / f"{target}-{len(mode)}.pdf"
            run(root, program, *mode, "pdf", pdf)
            verify_pdf(pdf, 1)
    if android:
        consumer("Printing.Android", PDF | PRINTING | {"Printing.Android"}, "net10.0-android")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--packages", type=Path, required=True)
    parser.add_argument("--version")
    parser.add_argument("--external-source", default="https://api.nuget.org/v3/index.json")
    parser.add_argument("--android", action="store_true")
    parser.add_argument("--print-pdf", action="store_true")
    args = parser.parse_args()
    if args.print_pdf and os.name != "nt":
        parser.error("--print-pdf requires Windows")
    if not args.version:
        project = ET.parse(HERE.parents[1] / "Directory.Build.props")
        args.version = project.findtext(".//Version")
    verify_feed(args.packages, args.version, args.android)
    with TemporaryDirectory(prefix="omni-") as work:
        directory = Path(work).resolve()
        if directory.is_relative_to(HERE.parents[1]):
            raise ValueError("Choose a temporary directory outside the repository")
        configure(directory, args.packages.resolve(), args.external_source)
        verify_template(directory, args.packages.resolve(), args.version)
        verify_consumers(directory, args.version, args.android, args.print_pdf)
    print("Independent consumer validation passed.")
