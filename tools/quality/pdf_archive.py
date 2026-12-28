"""Generate the sample corpus and validate each file against PDF/A-2b."""
import argparse
import hashlib
import io
from pathlib import Path
import subprocess
import tempfile
import urllib.request
import xml.etree.ElementTree as ET
import zipfile

URL = "https://software.verapdf.org/rel/1.30/verapdf-greenfield-1.30.4-installer.zip"
POSITIVE = {"canvas", "direct", "links", "matrix", "receipt", "sales", "selected", "shipping", "watermark"}


def download(target):
    with urllib.request.urlopen(URL, timeout=90) as response:
        data = response.read()
    if hashlib.sha256(data).hexdigest() != "04415ef3f149526a3048b9889723e81320ddf013bd891bcc7f0f297f3eadcc23":
        raise ValueError("Unexpected veraPDF installer checksum")
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        installer = archive.read("verapdf-greenfield-1.30.4/verapdf-izpack-installer-1.30.4.jar")
    with zipfile.ZipFile(io.BytesIO(installer)) as archive:
        pack = archive.read("resources/packs/pack-veraPDF CLI")
    # Only extract the embedded CLI jar, without executing the installer.
    jar = pack[pack.index(b"PK\x03\x04"):pack.rindex(b"PK\x05\x06") + 22]
    if hashlib.sha256(jar).hexdigest() != "61f833f6766ca277784fe70b2048161b2ca65ee0de2f3ba092b822ba883c63ac":
        raise ValueError("Unexpected veraPDF CLI checksum")
    target.write_bytes(jar)
    return target


def check(jar, directory):
    result = subprocess.run(["java", "-jar", jar, "--format", "xml", "--flavour", "2b", directory],
                            stdout=subprocess.PIPE, timeout=120)
    jobs = ET.fromstring(result.stdout).findall("./jobs/job")
    expected = {name: "true" for name in POSITIVE}
    expected["standard"] = "false"
    for job in jobs:
        name = Path(job.findtext("item/name")).stem
        report = job.find("validationReport")
        if (report is None or report.get("jobEndStatus") != "normal"
                or report.get("profileName") != "PDF/A-2b validation profile"):
            raise RuntimeError(f"Validation failed to run for {name}")
        actual = report.get("isCompliant")
        print(f"{name}: PDF/A-2b compliant = {actual}")
        if actual != expected.pop(name):
            raise ValueError(ET.tostring(report, encoding="unicode")[:1500])
    if expected or result.returncode not in (0, 1):
        raise RuntimeError(f"Missing files: {expected}, exit code: {result.returncode}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--jar", type=Path)
    parser.add_argument("--corpus", type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        corpus = args.corpus or root / "corpus"
        if not args.corpus:
            subprocess.run(["dotnet", "run", "--project", "samples/Reporting.Samples.CodeFirst",
                            "-c", "Release", "--no-launch-profile", "--", "--pdf-archive-check", corpus], check=True)
        check(args.jar or download(root / "verify.jar"), corpus)
