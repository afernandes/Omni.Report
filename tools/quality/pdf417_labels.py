"""Decode the shipping label after REPDOC replay and optional live Viewer rendering."""
import argparse
import io
import math
from pathlib import Path

import pypdfium2
import zxingcpp
from PIL import Image
from playwright.sync_api import sync_playwright


def check(image, angle, dpi, source, parcel=1):
    symbols = zxingcpp.read_barcodes(image, formats=zxingcpp.BarcodeFormat.PDF417)
    if len(symbols) != 1:
        raise ValueError(f"{source}: expected one PDF417, found {len(symbols)}")
    code = symbols[0]
    if code.bytes != f"OMNI-SHIP-{parcel:06}".encode() or code.rotation % 360 != angle:
        raise ValueError(f"{source}: {code.bytes} at {code.rotation} degrees")
    # Two columns, ten rows, 3X height and 2X quiet zones in an 80 x 32 mm box.
    origin = code.position.top_left
    for point, modules in ((code.position.top_right, 103), (code.position.bottom_left, 30)):
        length = math.hypot(point.x - origin.x, point.y - origin.y)
        expected = modules * (80 / 107) * dpi / 25.4
        if abs(length - expected) > max(4, expected * .02):
            raise ValueError(f"{source} at {dpi} dpi: {length} vs {expected}")


def verify(browser, directory, viewer, require_print):
    page = browser.new_page()
    total = printed = viewed = 0
    for dpi in (203, 300, 600):
        size = round(100 * dpi / 25.4)
        page.set_viewport_size({"width": size, "height": size})
        live = browser.new_page(viewport={"width": 1440, "height": 950},
                                device_scale_factor=dpi / 96) if viewer else None
        for angle in (0, 90, 180, 270):
            for mode in ("code", "canvas"):
                prefix = directory / f"40-{angle}-{mode}"
                for engine in ("gdi", "skia"):
                    path = f"{prefix}-{dpi}-{engine}.png"
                    with Image.open(path) as image:
                        if any(abs(n - size) > 1 for n in image.size):
                            raise ValueError(f"{path}: {image.size}")
                        check(image, angle, dpi, path)
                        total += 1
                page.goto(prefix.with_suffix(".svg").resolve().as_uri())
                check(Image.open(io.BytesIO(page.screenshot())), angle, dpi, prefix)
                total += 1
                for suffix in (".pdf", ".print.pdf"):
                    path = prefix.with_suffix(suffix)
                    if suffix == ".print.pdf" and not require_print and not path.exists():
                        continue
                    with pypdfium2.PdfDocument(path) as doc:
                        if len(doc) != 3:
                            raise ValueError(f"{path}: incorrect page count")
                        for index in range(3):
                            sheet = doc[index]
                            w, h = sheet.get_size()
                            if suffix == ".pdf" and any(abs(n * 25.4 / 72 - 100) > .25 for n in (w, h)):
                                raise ValueError(f"{path}: incorrect paper size")
                            limit = 102 * 72 / 25.4
                            crop = (0, max(0, h - limit), max(0, w - limit), 0)
                            bitmap = sheet.render(scale=dpi / 72, crop=crop)
                            check(bitmap.to_pil(), angle, dpi, path, index + 1)
                            bitmap.close()
                            printed += int(suffix == ".print.pdf")
                            total += 1
                if live:
                    route = "pdf417-shipping" + ("-canvas" if mode == "canvas" else "")
                    live.goto(f"{viewer.rstrip('/')}/report/{route}?angle={angle}", wait_until="networkidle")
                    symbol = live.locator(".viewer-host .page-svg svg:visible").first
                    image = Image.open(io.BytesIO(symbol.screenshot()))
                    check(image, angle, dpi, route)
                    viewed += 1
        if live:
            live.close()
    print(f"Verified {total} output readings including {printed} virtual prints, plus {viewed} Viewer readings.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--viewer")
    parser.add_argument("--require-print", action="store_true")
    args = parser.parse_args()
    with sync_playwright() as playwright:
        edge = playwright.chromium.launch(channel="msedge")
        try:
            verify(edge, args.directory, args.viewer, args.require_print)
        finally:
            edge.close()
