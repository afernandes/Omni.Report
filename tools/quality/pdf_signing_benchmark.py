"""Build isolated .NET consumers and compare optional PDF signing against plain export."""
import argparse
import json
import os
from pathlib import Path
from shutil import copyfile
from statistics import median
import subprocess
from xml.sax.saxutils import quoteattr

from pdf_signing_licenses import verify

ROOT = Path(__file__).resolve().parents[2]


def build(directory, signing, *, protection=False):
    directory.mkdir()
    name = "Reporting.Output.Pdf" + (".Protection" if protection else ".Signing" if signing else "")
    reference = ROOT / "src/Output" / name / (name + ".csproj")
    copyfile(ROOT / "global.json", directory / "global.json")
    copyfile(ROOT / "tools/quality/pdf_signing/Program.cs", directory / "Program.cs")
    copyfile(ROOT / "benchmarks/Reporting.Benchmarks/PdfMeasurementStream.cs", directory / "PdfMeasurementStream.cs")
    if protection:
        for file in ("StageRecorder.cs", "TestProtectionPolicy.cs"):
            copyfile(ROOT / "tests/Output/Reporting.Output.Pdf.Protection.Tests" / file, directory / file)
    if signing:
        copyfile(ROOT / "tests/Output/Reporting.Output.Pdf.Signing.Tests/TestIdentity.cs", directory / "TestIdentity.cs")
    (directory / "Consumer.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <DefineConstants>{"PROTECTION" if protection else "SIGNING" if signing else ""}</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include={quoteattr(str(reference))} />
  </ItemGroup>
</Project>
""", encoding="utf-8")
    subprocess.run(["dotnet", "build", "-c", "Release", "-m:3", "-nr:false", "-v:q"],
                   cwd=directory, check=True)
    return json.loads((directory / "obj/project.assets.json").read_text(encoding="utf-8-sig"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--paired", action="store_true", help="Repeat three pairs with the same executable")
    args = parser.parse_args()
    root = args.output.resolve()
    source = args.input.resolve(strict=True)
    if root.is_relative_to(ROOT):
        parser.error("Use a new output directory outside the repository.")
    root.mkdir(parents=True)
    plain = build(root / "plain", False)
    signed = build(root / "module", True)
    verify(plain, signed)
    for graph in [plain, signed]:
        if any(key.split("/")[0] in {"Reporting.Core", "Reporting.Viewer.Blazor", "Reporting.Designer.Blazor"}
               for key in graph["libraries"]):
            raise RuntimeError("Unexpected dependency in PDF consumer.")
    measure(root, source)
    summarize(root)
    if args.paired:
        measure(root, source, paired=True)


def measure(root, source, paired=False):
    output = root / "paired" if paired else root
    output.mkdir(exist_ok=True)
    modes = ["plain", "module", "signed"]
    results = []
    for run in range(1 if paired else 0, 4):
        order = modes[run % 3:] + modes[:run % 3]
        if paired:
            order = ["module", "signed"] if run % 2 else ["signed", "module"]
        for mode in order:
            folder = root / ("plain" if mode == "plain" else "module")
            temp = output / f"temp-{mode}-{run}"
            temp.mkdir()
            target = output / f"{mode}-{run}.pdf"
            command = ["dotnet", "bin/Release/net10.0/Consumer.dll", mode, source, target]
            env = dict(os.environ, TMP=str(temp), TEMP=str(temp), TMPDIR=str(temp))
            row = json.loads(subprocess.check_output(command, cwd=folder, env=env, text=True))
            row["run"] = run
            if row["pages"] != 2273 or list(temp.glob("omni-archive-*.tmp")):
                raise RuntimeError("Unexpected page count or leaked staging files.")
            if paired and not target.read_bytes().startswith((root / "plain-0.pdf").read_bytes()):
                raise ValueError("The control document changed.")
            print(row, flush=True)
            results.append(row)
            (output / "results.json").write_text(json.dumps(results, indent=2), encoding="utf-8")


def summarize(root):
    results = json.loads((root / "results.json").read_text(encoding="utf-8"))
    reference = (root / "plain-0.pdf").read_bytes()
    for row in results:
        mode, run = row["mode"], row["run"]
        output = (root / f"{mode}-{run}.pdf").read_bytes()
        if mode == "signed":
            if not output.startswith(reference) or row["staged"] != len(reference):
                raise ValueError("The signed revision must preserve the original PDF.")
        elif output != reference:
            raise ValueError("Ordinary PDF output changed.")
        if row["remaining"] or row["stages"] != int(mode == "signed"):
            raise ValueError("Unexpected staging behavior.")
    medians = {}
    for mode in ("plain", "module", "signed"):
        rows = [row for row in results if row["run"] and row["mode"] == mode]
        if sorted(row["run"] for row in rows) != [1, 2, 3]:
            raise ValueError("Expected three measured processes per mode.")
        medians[mode] = {k: median(row[k] for row in rows) for k in rows[0] if k not in {"run", "mode"}}
        print(mode, medians[mode])
    for key in ("elapsed", "managed", "privateBytes", "resident", "allocated"):
        if medians["module"][key] > medians["plain"][key] * 1.1:
            print(f"Investigate ordinary export regression: {key}")


if __name__ == "__main__":
    main()
