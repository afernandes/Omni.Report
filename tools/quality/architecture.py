"""Check repository boundaries before restoring any application projects."""
from graphlib import CycleError, TopologicalSorter
from pathlib import Path
import hashlib
import json
import subprocess
import xml.etree.ElementTree as ET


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
        if not source.startswith("src/"):
            continue
        invalid = sorted(path for path in dependencies if not path.startswith("src/"))
        if invalid:
            raise ValueError(f"Production project {source} depends on non-production projects: {invalid}")
        name = Path(source).stem
        names = [Path(path).stem for path in dependencies]
        if name == "Reporting.Core" and dependencies:
            raise ValueError(f"Core must remain independent: {names}")
        if name in {"Reporting.Layout", "Reporting.Rendering"}:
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
