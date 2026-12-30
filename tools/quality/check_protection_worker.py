"""Build an independent server consumer outside the checkout and verify its prepared output."""
import json
import os
from pathlib import Path
from shutil import copyfile
import subprocess
import sys
import tempfile
from xml.sax.saxutils import escape

from pdf_protection import verify_complex
from pdf_signing_licenses import graph, verify

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "src/Output/Reporting.Output.Pdf.Protection/Reporting.Output.Pdf.Protection.csproj"
TEMPLATE = Path(__file__).with_name("pdf_protection_worker")


def check(folder, service):
    with tempfile.TemporaryDirectory(prefix="omni-consumer-") as directory:
        work = Path(directory)
        if work.is_relative_to(ROOT):
            raise ValueError("Use an external temporary directory")
        for source in TEMPLATE.glob("*.cs"):
            copyfile(source, work / source.name)
        policy = ROOT / "tests/Output/Reporting.Output.Pdf.Protection.Tests/TestProtectionPolicy.cs"
        copyfile(policy, work / policy.name)
        for name in ("matrix", "contract", "shipping"):
            copyfile(folder / (name + ".repdoc"), work / (name + ".repdoc"))
        project = (TEMPLATE / "Consumer.csproj.in").read_text(encoding="utf-8")
        (work / "Consumer.csproj").write_text(project.replace("__PROJECT__", escape(str(PROJECT))), encoding="utf-8")
        subprocess.run(["dotnet", "build", "-c", "Release", "-v:q", "-nr:false",
                        f"-p:ServiceProbe={str(service).lower()}"], cwd=work, check=True)
        assets = json.loads((work / "obj/project.assets.json").read_text(encoding="utf-8-sig"))
        verify(graph(""), assets)
        allowed = {"Drawing", "Canvas", "Document", "Rendering.Skia", "Output", "Output.Pdf", "Output.Pdf.Protection"}
        projects = {key.split("/")[0].removeprefix("AndersonN.Omni.Report.")
                    for key, item in assets["libraries"].items() if item["type"] == "project"}
        if projects != allowed:
            raise ValueError(f"Unexpected project graph: {projects}")
        framework = "net10.0-windows" if service else "net10.0"
        subprocess.run(["dotnet", str(work / "bin/Release" / framework / "Consumer.dll"), str(work)],
                       cwd=work, check=True, timeout=120)
        verify_complex(folder, work)
        print(f"{framework}: independent consumer and queue verified")


if __name__ == "__main__":
    check(Path(sys.argv[1]), False)
    if os.name == "nt":
        check(Path(sys.argv[1]), True)
