"""Verify the synthetic protection corpus with the independent PDFium reader."""
from pathlib import Path
import sys

import pypdfium2 as pdf


def snapshot(document):
    pages = []
    for index in range(len(document)):
        page = document[index]
        text = page.get_textpage()
        bitmap = page.render(scale=2)
        pages.append((text.get_text_bounded(), bytes(bitmap.buffer)))
        bitmap.close()
        text.close()
        page.close()
    return pages


def verify_complex(folder, worker=None):
    for name in ("contract", "matrix", "shipping"):
        target = worker / (name + ".worker.pdf") if worker else folder / (name + ".protected.pdf")
        with pdf.PdfDocument(folder / (name + ".original.pdf")) as original:
            with pdf.PdfDocument(target, password="Sãles-東京-42") as document:
                if pdf.raw.FPDF_GetSecurityHandlerRevision(document) != 6 or snapshot(document) != snapshot(original):
                    raise ValueError(f"{name}: invalid protection or document mismatch")
                if name == "shipping":
                    import zxingcpp
                    for i in range(len(document)):
                        def decode(page):
                            image = page.render(scale=4).to_pil()
                            return [x.bytes for x in zxingcpp.read_barcodes(image, formats=zxingcpp.BarcodeFormat.PDF417)]
                        codes = decode(document[i])
                        if not codes or codes != decode(original[i]):
                            raise ValueError(f"{name}: PDF417 mismatch on page {i + 1}")
                print(f"{name}: {len(document)} selected pages verified")


def verify(folder):
    with pdf.PdfDocument(folder / "original.pdf") as original:
        baseline = snapshot(original)
    # Mask only the reader permissions defined by the PDF specification.
    permissions = {
        "report": 0x204, "prepared": 0x204, "canvas": 0x204,
        "defaults": 0xA14, "locked": 0x210, "editable": 0x728,
    }
    for name, expected in permissions.items():
        path = folder / (name + ".pdf")
        for password in (None, "incorrect"):
            try:
                with pdf.PdfDocument(path, password=password):
                    raise ValueError(f"{name}: opened without the correct password")
            except pdf.PdfiumError:
                pass
        with pdf.PdfDocument(path, password="Test-Owner-42") as document:
            if len(document) == 0:
                raise ValueError(f"{name}: missing pages")
        with pdf.PdfDocument(path, password="Sãles-東京-42") as document:
            if pdf.raw.FPDF_GetSecurityHandlerRevision(document) != 6:
                raise ValueError(f"{name}: unexpected security revision")
            if pdf.raw.FPDF_GetDocPermissions(document) & 0xF3C != expected:
                raise ValueError(f"{name}: unexpected permissions")
            if snapshot(document) != (baseline[:1] if name in ("prepared", "canvas") else baseline):
                raise ValueError(f"{name}: text or pixels differ")
            print(f"{name}: reader, owner, revision, permissions, text and pixels verified")


if __name__ == "__main__":
    verify(Path(sys.argv[1]))
    verify_complex(Path(sys.argv[1]))
