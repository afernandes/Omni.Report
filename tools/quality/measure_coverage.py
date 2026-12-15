"""Union tracked production lines across Coverlet reports without counting duplicate attachments."""
from collections import defaultdict
from pathlib import Path
import argparse
import hashlib
import json
import re
import subprocess
import xml.etree.ElementTree as ET


def merge_reports(reports, sources):
    projects = {Path(path).stem: Path(path).parent for path in sources if path.endswith(".csproj")}
    lines = defaultdict(dict)
    unique = set()
    for report in reports:
        digest = hashlib.sha256(report.read_bytes()).digest()
        if digest in unique:
            continue
        unique.add(digest)
        for package in ET.parse(report).iter("package"):
            name = package.attrib["name"]
            if name not in projects:
                continue
            for cls in package.iter("class"):
                relative = cls.attrib["filename"].replace("\\", "/").removeprefix("src/")
                path = "src/" + relative
                if path not in sources:
                    path = (projects[name] / relative).as_posix()
                if path not in sources:
                    continue
                for line in cls.findall("lines/line"):
                    key = path, int(line.attrib["number"])
                    match = re.search(r"\((\d+)/(\d+)\)", line.get("condition-coverage", ""))
                    if line.get("branch") == "True" and not match:
                        raise ValueError(f"Missing condition counts: {key}")
                    covered, total = map(int, match.groups()) if match else (0, 0)
                    current = int(line.attrib["hits"]) > 0, covered, total
                    old = lines[name].get(key, (0, 0, 0))
                    # Cobertura has no stable branch IDs. Do not add hits from potentially identical branches.
                    lines[name][key] = tuple(map(max, zip(old, current)))
    if not lines:
        raise ValueError("No production coverage found")
    return lines


def summarize(values):
    rows = list(values)
    hits, branches, conditions = map(sum, zip(*rows))
    return {"lineHits": hits, "lines": len(rows), "branchHits": branches, "branches": conditions}


def violations(summary, limits):
    errors = []
    for name, minimum in limits.items():
        if name not in summary:
            errors.append(f"{name}: missing coverage")
            continue
        actual = summary[name]
        for kind, denominator in (("line", "lines"), ("branch", "branches")):
            total = actual[denominator]
            threshold = minimum.get(kind)
            if threshold is None:
                continue
            hits = actual[kind + "Hits"]
            if total == 0 or hits * 100 < threshold * total:
                errors.append(f"{name} {kind}: {hits}/{total} below {threshold}%")
    return errors


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("results", type=Path)
    parser.add_argument("--limits", type=Path, default=Path(__file__).with_name("coverage.json"))
    args = parser.parse_args()
    sources = set(subprocess.check_output(["git", "ls-files", "src"], text=True).splitlines())
    lines = merge_reports(args.results.rglob("coverage.cobertura.xml"), sources)
    summary = {name: summarize(group.values()) for name, group in sorted(lines.items())}
    summary["total"] = summarize(row for group in lines.values() for row in group.values())
    (args.results / "coverage-summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    for name, counts in summary.items():
        print(name, counts)
    errors = violations(summary, json.loads(args.limits.read_text(encoding="utf-8")))
    if errors:
        raise SystemExit("\n".join(errors))


if __name__ == "__main__":
    main()
