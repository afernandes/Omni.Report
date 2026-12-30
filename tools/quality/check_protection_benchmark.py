"""Read the 100,000-row synthetic benchmark independently with the existing PDFium test tool."""
from pathlib import Path
import re
import sys

import pypdfium2 as pdf


def verify_large(root):
    for name in ("protected-0", "protected-1", "protected-2", "protected-3", "load/first", "load/second"):
        with pdf.PdfDocument(root / (name + ".pdf"), password="Sãles-東京-42") as checked:
            if len(checked) != 2273 or pdf.raw.FPDF_GetSecurityHandlerRevision(checked) != 6:
                raise ValueError(f"{name}: incomplete or invalid protected output.")
    target = root / "protected-3.pdf"
    for password in (None, "incorrect"):
        try:
            with pdf.PdfDocument(target, password=password):
                raise ValueError("Opening password was not enforced.")
        except pdf.PdfiumError:
            pass
    with pdf.PdfDocument(root / "plain-0.pdf") as source, pdf.PdfDocument(target, password="Sãles-東京-42") as result:
        if len(source) != 2273 or len(result) != len(source):
            raise ValueError("Unexpected page count.")
        if pdf.raw.FPDF_GetSecurityHandlerRevision(result) != 6 or pdf.raw.FPDF_GetDocPermissions(result) & 0xF3C != 0x200:
            raise ValueError("Unexpected permissions or revision.")
        expected = 1
        for index in range(len(source)):
            render_pixels = index in (0, len(source) // 2, len(source) - 1)
            before = read_page(source, index, render_pixels)
            after = read_page(result, index, render_pixels)
            if before != after:
                raise ValueError(f"Mismatch on page {index + 1}.")
            for order in re.findall(r"Order (\d+)", after[0]):
                if int(order) != expected:
                    raise ValueError(f"Expected order {expected}.")
                expected += 1
        if expected != 100001:
            raise ValueError("Incomplete order sequence.")
    print("Verified 100,000 orders, 2,273 pages, three raster samples, revision and permissions.")


def read_page(document, index, render):
    page = document[index]
    try:
        text = page.get_textpage()
        content = text.get_text_bounded()
        text.close()
        if not render:
            return content, None
        bitmap = page.render(scale=2)
        pixels = bytes(bitmap.buffer)
        bitmap.close()
        return content, pixels
    finally:
        page.close()


if __name__ == "__main__":
    verify_large(Path(sys.argv[1]))
