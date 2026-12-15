"""Check C# whitespace only on files changed since the PR base or previous push."""
import argparse
from pathlib import Path
import subprocess


def changed_files(base):
    args = ["git", "diff", "--name-only", "-z", "--diff-filter=ACMR", base, "--", "*.cs"]
    paths = subprocess.check_output(args).decode("utf-8").split("\0")
    return [p for p in paths if p and Path(p).is_file()]


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("base")
    parser.add_argument("--fix", action="store_true")
    options = parser.parse_args()
    files = changed_files(options.base)
    print(f"Checking {len(files)} C# files", flush=True)
    command = ["dotnet", "format", "whitespace", ".", "--folder"]
    if not options.fix:
        command.append("--verify-no-changes")
    for start in range(0, len(files), 100):
        subprocess.run(command + ["--include", *files[start:start + 100]], check=True)
