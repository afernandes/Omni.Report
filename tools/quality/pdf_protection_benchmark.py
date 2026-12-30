"""Compare protected and ordinary PDF in isolated processes with a 100,000-row REPDOC."""
import argparse
import json
import os
from pathlib import Path
from shutil import copyfile
from statistics import median
import subprocess

from pdf_signing_benchmark import ROOT, build
from pdf_signing_licenses import verify


def measure(source, root):
    plain = build(root / "plain", False)
    module = build(root / "module", False, protection=True)
    verify(plain, module)
    if "PDFsharp/6.2.4" not in module["libraries"] or any(
            dependency.startswith("PDFsharp/") for dependency in plain["libraries"]):
        raise ValueError("Unexpected PDF provider or baseline dependency.")
    modes = ["plain", "module", "protected"]
    results = []
    for run in range(4):
        for mode in modes[run % 3:] + modes[:run % 3]:
            temp = root / f"tmp-{mode}-{run}"
            temp.mkdir()
            target = root / f"{mode}-{run}.pdf"
            folder = root / ("plain" if mode == "plain" else "module")
            env = dict(os.environ, TMP=str(temp), TEMP=str(temp), TMPDIR=str(temp))
            command = ["dotnet", "bin/Release/net10.0/Consumer.dll", mode, source, target]
            row = json.loads(subprocess.check_output(command, cwd=folder, env=env, text=True))
            row["run"] = run
            reference = root / "plain-0.pdf"
            if row["pages"] != 2273 or row["remaining"] or list(temp.glob("omni-archive-*.tmp")):
                raise RuntimeError("Unexpected page count or temporary file leak.")
            if mode == "protected":
                if row["staged"] != reference.stat().st_size + target.stat().st_size:
                    raise RuntimeError("Unexpected temporary storage volume.")
            elif target.read_bytes() != reference.read_bytes():
                raise RuntimeError("Ordinary output changed.")
            results.append(row)
            print(mode, run, row["elapsed"], flush=True)
            (root / "results.json").write_text(json.dumps(results, indent=2), encoding="utf-8")
    summarize(results)


def summarize(results):
    summaries = {}
    modes = ("plain", "module", "protected")
    for mode in modes:
        rows = [row for row in results if row["run"] and row["mode"] == mode]
        if sorted(row["run"] for row in rows) != [1, 2, 3]:
            raise ValueError(f"{mode}: expected three measured processes.")
        summaries[mode] = {key: median(row[key] for row in rows)
                           for key in rows[0] if key not in ("run", "mode")}
        print(mode, summaries[mode])
    for key in ("elapsed", "managed", "privateBytes", "resident", "allocated"):
        if summaries["module"][key] > summaries["plain"][key] * 1.1:
            print(f"Investigate ordinary export regression: {key}")
    return summaries


def stress(source, root):
    folder = root / "module"
    target = root / "load"
    target.mkdir()
    copyfile(Path(__file__).with_name("pdf_protection_load") / "Program.cs", folder / "Program.cs")
    subprocess.run(["dotnet", "build", "-c", "Release", "--no-restore", "-nr:false", "-v:q"],
                   cwd=folder, check=True)
    env = dict(os.environ, TMP=str(target), TEMP=str(target), TMPDIR=str(target))
    command = ["dotnet", "bin/Release/net10.0/Consumer.dll", source, target]
    result = json.loads(subprocess.check_output(command, cwd=folder, env=env, text=True))
    (root / "load.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(result)


def save_report(root, measured, load):
    report = {"records": 100000, "warmupRun": 0, "runs": measured, "load": load}
    (root / "pdf-protection.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    root = args.output.resolve()
    if root.is_relative_to(ROOT):
        parser.error("Use a fresh directory outside the repository.")
    root.mkdir(parents=True)
    source = args.input.resolve(strict=True)
    measure(source, root)
    stress(source, root)
    measured = json.loads((root / "results.json").read_text(encoding="utf-8"))
    load = json.loads((root / "load.json").read_text(encoding="utf-8"))
    save_report(root, measured, load)
