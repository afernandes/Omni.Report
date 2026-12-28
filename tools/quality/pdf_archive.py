"""Generate the sample corpus and validate each file against PDF/A-2b."""
import argparse
import hashlib
import io
import os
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


def verify_signature(path):
    # External reader, no trust-store changes for the ephemeral fixture.
    result = subprocess.run(["pdfsig", "-nocert", path], capture_output=True, text=True,
                            timeout=90, env=dict(os.environ, LC_ALL="C"))
    if (result.returncode or result.stdout.count("Signature Validation:") != 1
            or "Signature Validation: Signature is Valid." not in result.stdout
            or "Total document signed" not in result.stdout):
        raise ValueError(f"Unexpected signature status for {path.name}: {result.stdout}")
    print(f"{path.name}: signature valid, full coverage")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--signed", action="store_true", help="Also exercise server signing after a Release build")
    parser.add_argument("--pdfsig", action="store_true", help="Verify final files with the external Poppler CLI")
    parser.add_argument("--jar", type=Path)
    parser.add_argument("--corpus", type=Path)
    args = parser.parse_args()
    if args.pdfsig and not args.signed:
        parser.error("--pdfsig requires --signed")
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        corpus = args.corpus or root / "corpus"
        if not args.corpus:
            subprocess.run(["dotnet", "run", "--project", "samples/Reporting.Samples.CodeFirst",
                            "-c", "Release", "--no-launch-profile", "--", "--pdf-archive-check", corpus], check=True)
        jar = (args.jar or download(root / "verify.jar")).resolve()
        check(jar, corpus)
        if args.signed:
            signed = root / "signed"
            signed.mkdir()
            env = dict(os.environ, OMNI_SIGNED_CORPUS=str(signed.resolve()), OMNI_SIGNING_JAR=str(jar))
            subprocess.run(["dotnet", "test", "tests/Output/Reporting.Output.Pdf.Signing.Tests",
                            "--no-build", "-c", "Release", "--filter",
                            "FullyQualifiedName~SignedArchiveTests|FullyQualifiedName~SignedPdfTests"],
                           env=env, check=True)
            documents = POSITIVE | {"standard", "designer"}
            if env.get("OMNI_LARGE_DOCUMENT"):
                documents.add("large")
            for name in sorted(documents):
                content = (signed / (name + ".pdf")).read_bytes()
                if b"/ByteRange " not in content or b"/adbe.pkcs7.detached" not in content:
                    raise ValueError(f"Missing PDF signature in {name}")
                if args.pdfsig:
                    verify_signature(signed / (name + ".pdf"))
            print("Verified signed output corpus.")
