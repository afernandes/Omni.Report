"""Run isolated P2.4A workloads and summarize anonymous document visits."""
import argparse
import json
import math
import os
from pathlib import Path
from statistics import median
import subprocess

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "benchmarks/Reporting.Benchmarks"
SCENARIOS = ("simple", "grouped", "labels", "images", "slow")
SIZES = (10_000, 100_000, 1_000_000)


def reuse_frequency(histogram):
    """Map visits per eligible revision to the number of such revisions."""
    if not isinstance(histogram, dict) or not histogram:
        raise ValueError("Expected a non-empty anonymous visit histogram.")
    for key, value in histogram.items():
        if (not isinstance(key, str) or not key.isascii() or not key.isdecimal()
                or key.startswith("0") or type(value) is not int or value < 1):
            raise ValueError("Visits and revision counts must be positive integers.")
    visits = sum(int(k) * n for k, n in histogram.items())
    revisions = sum(histogram.values())
    return {"visits": visits, "revisions": revisions, "potentialHits": visits - revisions}


def stats(values):
    data = sorted(values)
    if not data or any(not math.isfinite(value) or value < 0 for value in data):
        raise ValueError("Invalid measurement.")
    return {"samples": len(data), "p50": median(data),
            "p95": data[math.ceil(len(data) * .95) - 1] if len(data) >= 20 else None}


def compare_misses(groups):
    comparisons = {}
    for consumers in (1, 4, 16):
        for keys in sorted({1, consumers}):
            prefix = f"{consumers}-{keys}"
            baseline = groups[prefix + "-independent"]
            miss = groups[prefix + "-miss"]
            old, new = baseline["latencyMs"]["p95"], miss["latencyMs"]["p95"]
            delta = 100 * (new - old) / old
            comparisons[prefix] = {"p95ChangePercent": delta, "withinFivePercent": new <= old * 1.05,
                                   "avoidedReads": baseline["reads"] - miss["reads"]}
    return comparisons


def project(row, frequency):
    """Serial visits to the first page, assuming one valid preparation per revision."""
    prepare = row["prepareFirstMs"]
    total = frequency["visits"] * prepare
    retained = frequency["revisions"] * prepare + frequency["potentialHits"] * row["retainedMs"]
    persisted = (frequency["revisions"] * (prepare + row["saveMs"])
                 + frequency["potentialHits"] * row["reopenMs"])
    return {"baselineMs": total, "retainedMs": retained, "persistedMs": persisted}


def batches(windows):
    for size in SIZES:
        for scenario in SCENARIOS if size != SIZES[-1] else ("simple",):
            yield f"{scenario}-{size}", "--reuse", scenario, size, 20 if size == SIZES[0] else 3
    if windows:
        for size in SIZES:
            yield f"disk-{size}", "--reuse-io", size, 20
    yield "burst", "--reuse-burst", 1000, 20
    for size in SIZES:
        yield f"readers-{size}", "--reuse-readers", size, 20
    yield "confirmation", "--reuse-burst", 1000, 60


def check_runs(rows, runs):
    if sorted(row["run"] for row in rows) != list(range(1, runs + 1)):
        raise ValueError("Missing or duplicate run.")


def summarize_bursts(rows, count, runs, scenario="burst"):
    groups = {}
    modes = ("independent", "miss", "retained", "reopened") if scenario == "burst" else ("retained", "reopened")
    for row in rows:
        n, keys, mode = row["consumers"], row["keys"], row["mode"]
        expected = n if mode == "independent" else keys if mode == "miss" else 0
        if (row["count"] != count or row["scenario"] != scenario or len(row["latencyMs"]) != n
                or (scenario == "burst" and row["reads"] != expected)):
            raise ValueError("Unexpected burst or source read count.")
        groups.setdefault((n, keys, mode), []).append(row)
    if set(groups) != {(n, k, m) for n in (1, 4, 16) for k in (1, n) for m in modes
                       if scenario == "burst" or m == "reopened" or k == 1}:
        raise ValueError("Incomplete burst matrix.")
    result = {}
    for (n, keys, mode), records in sorted(groups.items()):
        check_runs(records, runs)
        result[f"{n}-{keys}-{mode}"] = {
            "reads": records[0].get("reads"),
            "latencyMs": stats(t for record in records for t in record["latencyMs"]),
            "elapsedMs": stats(record["elapsedMs"] for record in records),
            "allocatedBytes": stats(record["allocatedBytes"] for record in records),
            "processPeakBytes": max(record["peakBytes"] for record in records)
        }
    return result


def summarize(folder, frequency, windows):
    results = {"frequency": frequency, "sequential": {}, "disk": {}, "readers": {}}
    for name, command, *args in batches(windows):
        rows = [json.loads(line) for line in (folder / f"{name}.jsonl").read_text(encoding="utf-8-sig").splitlines()]
        count, runs = args[-2:]
        if command == "--reuse-burst":
            results[name] = summarize_bursts(rows, count, runs)
            comparison = "missComparison" if name == "burst" else "confirmationComparison"
            results[comparison] = compare_misses(results[name])
            continue
        if command == "--reuse-readers":
            results["readers"][name] = summarize_bursts(rows, count, runs, "readers")
            continue
        check_runs(rows, runs)
        if any(f"{r['scenario']}-{r['count']}" != name for r in rows):
            raise ValueError("Mismatched workload.")
        if command == "--reuse-io":
            results["disk"][name] = {k: stats(r[k] for r in rows) for k in ("coldMs", "warmMs")}
            continue
        if any(r["reads"] != 2 or r["reuseReads"] or r["pages"] != rows[0]["pages"] for r in rows):
            raise ValueError("Page or source read mismatch.")
        metrics = {k: stats(r[k] for r in rows) for k in rows[0] if k.endswith(("Ms", "Bytes")) and k != "peakBytes"}
        models = [project(r, frequency) for r in rows]
        savings = {mode: median(100 * (1 - model[mode] / model["baselineMs"]) for model in models)
                   for mode in ("retainedMs", "persistedMs")}
        results["sequential"][name] = {
            "pages": rows[0]["pages"], "maxRowsAtFirst": max(r["rowsAtFirst"] for r in rows),
            "reuseReads": rows[0]["reuseReads"], "projectedSavingsPercent": savings,
            "processPeakBytes": max(r["peakBytes"] for r in rows), "metrics": metrics,
            "projection": {k: stats(m[k] for m in models) for k in models[0]}
        }
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--summarize-only", action="store_true")
    parser.add_argument("--histogram", type=Path, help="Anonymous JSON counts by visits per eligible revision.")
    args = parser.parse_args()
    histogram = json.loads(args.histogram.read_text(encoding="utf-8-sig")) if args.histogram else {"5": 1}
    frequency = reuse_frequency(histogram)
    if not args.summarize_only:
        args.folder.mkdir(parents=True, exist_ok=False)
        subprocess.run(["dotnet", "build", str(PROJECT), "-c", "Release"], cwd=ROOT, check=True)
        dll = PROJECT / "bin/Release/net10.0/Reporting.Benchmarks.dll"
        for name, *command in batches(os.name == "nt"):
            print(name, flush=True)
            with (args.folder / f"{name}.jsonl").open("xb") as output:
                subprocess.run(["dotnet", str(dll), *map(str, command)], stdout=output, cwd=ROOT, check=True)
    windows = os.name == "nt" or any(args.folder.glob("disk-*.jsonl"))
    summary = summarize(args.folder, frequency, windows)
    (args.folder / "summary.json").write_text(json.dumps(summary, indent=2, allow_nan=False), encoding="utf-8")


if __name__ == "__main__":
    main()
