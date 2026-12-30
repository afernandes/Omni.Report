"""Reject non-MIT dependencies added by the optional PDF modules."""
import json
from pathlib import Path
import xml.etree.ElementTree as ET


def graph(suffix):
    path = Path("src/Output") / ("Reporting.Output.Pdf" + suffix) / "obj/project.assets.json"
    return json.loads(path.read_text(encoding="utf-8-sig"))


def verify(standard, signing):
    baseline = standard["libraries"]
    for name, entry in signing["libraries"].items():
        if entry["type"] == "project" or name in baseline:
            continue
        files = [Path(root) / entry["path"] for root in signing["packageFolders"]]
        package = next(path for path in files if path.is_dir())
        metadata = ET.parse(next(package.glob("*.nuspec")))
        license_node = metadata.find(".//{*}metadata/{*}license")
        if (license_node is None or license_node.get("type") != "expression"
                or license_node.text != "MIT"):
            raise ValueError(f"PDF integration requires an explicit MIT license for {name}")
        if any("/native/" in file.lower() for file in entry["files"]):
            raise ValueError(f"New native assets require a separate license review: {name}")
        print(f"{name}: MIT")


if __name__ == "__main__":
    verify(graph(""), graph(".Signing"))
    protection = graph(".Protection")
    if "PDFsharp/6.2.4" not in protection["libraries"]:
        raise ValueError("PDFsharp requires manual version and license approval")
    verify(graph(""), protection)
