from pathlib import Path
import subprocess
import unittest
from unittest.mock import patch

from pdf_archive import verify_signature


class PdfSignatureAcceptanceTests(unittest.TestCase):
    @patch("pdf_archive.subprocess.run")
    def test_verify_signature_requires_one_valid_signature_and_full_coverage(self, run):
        valid = "Signature Validation: Signature is Valid.\nTotal document signed"
        run.return_value = subprocess.CompletedProcess([], 0, valid)
        verify_signature(Path("test.pdf"))
        for status in ("", valid.replace("Valid.", "Invalid."), valid.replace("Total", "Partial"), valid + valid):
            with self.subTest(output=status):
                run.return_value = subprocess.CompletedProcess([], 0, status)
                with self.assertRaises(ValueError):
                    verify_signature(Path("test.pdf"))

    @patch("pdf_archive.subprocess.run")
    def test_verify_signature_reader_failure_rejects_output(self, run):
        run.return_value = subprocess.CompletedProcess([], 1, "Signature Validation: Signature is Valid. Total document signed")
        with self.assertRaises(ValueError):
            verify_signature(Path("test.pdf"))
