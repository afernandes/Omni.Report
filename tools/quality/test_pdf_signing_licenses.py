from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from pdf_signing_licenses import verify


class SigningLicenseTests(unittest.TestCase):
    def test_new_packages_require_exact_mit_and_no_unreviewed_native_libraries(self):
        with TemporaryDirectory() as directory:
            path = Path(directory) / "signer"
            path.mkdir()
            package = {"type": "package", "path": "signer", "files": []}
            signing = {"libraries": {"Signer/1.0": package}, "packageFolders": {directory: {}}}
            baseline = {"libraries": {}}
            for license_name in ("", "Apache-2.0", "MIT OR GPL-3.0", "MIT"):
                (path / "signer.nuspec").write_text(
                    '<package><metadata><license type="expression">' + license_name +
                    '</license></metadata></package>', encoding="utf-8")
                if license_name == "MIT":
                    verify(baseline, signing)
                else:
                    with self.assertRaises(ValueError):
                        verify(baseline, signing)
            package["files"].append("runtimes/linux-x64/native/extra.so")
            with self.assertRaises(ValueError):
                verify(baseline, signing)
