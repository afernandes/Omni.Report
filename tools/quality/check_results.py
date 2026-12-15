"""Require completed test projects, and allow Docker skips only in the separate Windows job."""
from pathlib import Path
import argparse
import xml.etree.ElementTree as ET


def verify(results, allow_database_skips=False, solution="OmniReport.slnx"):
    projects = {Path(project.attrib["Path"]).stem for project in ET.parse(solution).iter("Project")
                if project.attrib["Path"].startswith("tests/")}
    completed = set()
    for trx in results.glob("*.trx"):
        tree = ET.parse(trx)
        if tree.find(".//{*}ResultSummary").get("outcome") != "Completed":
            raise ValueError(f"Unsuccessful run: {trx}")
        storage = {test.get("id"): Path(test.attrib["storage"].replace("\\", "/")).stem.lower()
                   for test in tree.iterfind(".//{*}UnitTest")}
        for result in tree.iterfind(".//{*}UnitTestResult"):
            project = storage[result.attrib["testId"]]
            if (allow_database_skips and project == "reporting.datasources.integration.tests"
                    and result.get("outcome") == "NotExecuted"):
                continue
            if result.get("outcome") != "Passed":
                raise ValueError(f"Unexpected result: {result.attrib['testName']}")
            completed.add(project)
    expected = {name.lower() for name in projects}
    if allow_database_skips:
        expected.discard("reporting.datasources.integration.tests")
    if not expected or expected - completed:
        raise ValueError(f"Missing results: {sorted(expected - completed)}")
    print(f"Validated {len(completed)} test assemblies.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("results", type=Path)
    parser.add_argument("--allow-database-skips", action="store_true")
    args = parser.parse_args()
    verify(args.results, args.allow_database_skips)
