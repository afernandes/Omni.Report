import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
from zipfile import ZipFile

from distribution import PREFIX, expected_packages, verify_assets, verify_feed, verify_pdf


class DistributionTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.folder = Path(directory.name)

    def package(self, name, version="1.0.0", dependency="", template_version="1.0.0"):
        with ZipFile(self.folder / f"{name}.nupkg", "w") as package:
            package.writestr("README.md", "Test")
            package.writestr("Package.nuspec", f"""
                <package><metadata><id>{PREFIX}{name}</id><version>{version}</version>
                <dependencies>{dependency}</dependencies></metadata></package>""")
            if name == "Templates":
                package.writestr("content/component-library/ReportComponentLibrary.csproj", f"""
                    <Project><ItemGroup><PackageReference Include="{PREFIX}CodeFirst" Version="{template_version}"/>
                    </ItemGroup></Project>""")
        with ZipFile(self.folder / f"{name}.snupkg", "w") as symbols:
            symbols.writestr("lib/net10.0/Test.pdb", b"symbols")

    def test_expected_packages_with_optional_rdl_includes_both_serializers(self):
        for android in (False, True):
            names = expected_packages(android)
            self.assertIn(PREFIX + "Serialization", names)
            self.assertIn(PREFIX + "Serialization.Rdl", names)

    def test_verify_feed_experimental_signing_package_rejected(self):
        for android in (False, True):
            names = expected_packages(android)
            self.assertIn(PREFIX + "Output.Pdf", names)
            self.assertNotIn(PREFIX + "Output.Pdf.Signing", names)
        for name in expected_packages(False):
            self.package(name.removeprefix(PREFIX))
        self.package("Output.Pdf.Signing")
        with self.assertRaisesRegex(ValueError, r"inventory mismatch: .*Output\.Pdf\.Signing"):
            verify_feed(self.folder, "1.0.0", False)

    def test_verify_feed_missing_package_rejected(self):
        self.package("Drawing")
        with self.assertRaisesRegex(ValueError, "inventory mismatch"):
            verify_feed(self.folder, "1.0.0", False)

    def test_verify_feed_mixed_versions_rejected(self):
        self.package("Canvas", "0.1.1")
        with self.assertRaisesRegex(ValueError, "expected version"):
            verify_feed(self.folder, "1.0.0", False)

    def test_verify_feed_old_template_reference_rejected(self):
        self.package("Templates", template_version="0.1.1")
        with self.assertRaisesRegex(ValueError, "template"):
            verify_feed(self.folder, "1.0.0", False)

    def test_verify_feed_stale_dependency_rejected(self):
        self.package("Drawing")
        self.package("Canvas", dependency=f'<dependency id="{PREFIX}Drawing" version="0.1.1"/>')
        with patch("distribution.expected_packages", return_value={PREFIX + "Drawing", PREFIX + "Canvas"}):
            with self.assertRaisesRegex(ValueError, "Unresolved reference"):
                verify_feed(self.folder, "1.0.0", False)

    def test_verify_assets_extra_core_or_project_rejected(self):
        assets = self.folder / "project.assets.json"
        for extra, kind in ((PREFIX + "Core", "package"), ("Local", "project")):
            libraries = {PREFIX + "Drawing/1.0.0": {"type": "package"}, extra + "/1.0.0": {"type": kind}}
            assets.write_text(json.dumps({"libraries": libraries}), encoding="utf-8")
            with self.subTest(extra=extra), self.assertRaisesRegex(ValueError, "dependency mismatch"):
                verify_assets(assets, {"Drawing"}, "1.0.0")

    def test_verify_pdf_truncation_and_wrong_page_count_rejected(self):
        pdf = self.folder / "test.pdf"
        pdf.write_bytes(b"%PDF-1.7 /Type /Pages /Type /Page %%EOF")
        verify_pdf(pdf, 1)
        with self.assertRaisesRegex(ValueError, "page count"):
            verify_pdf(pdf, 2)
        pdf.write_bytes(b"%PDF-1.7 /Type /Page")
        with self.assertRaisesRegex(ValueError, "Invalid PDF"):
            verify_pdf(pdf, 1)
