"""Read GS1 sample output at printer resolutions and check the GS1 syntax engine."""
import argparse
import ctypes as ct
import io
from pathlib import Path

import pypdfium2
import zxingcpp
from PIL import Image
from playwright.sync_api import sync_playwright


def expected(number):
    if number == 37:
        return {"]C1": b"00106141400000000010"}
    if number == 38:
        return {"]d2": b"0109520123456788112601011727123110L000001\x1d21000001"}
    return {"]E0": b"9520123456788", "]Q1": b"https://example.org/01/09520123456788/10/L000001/21/000001"}


def read(image, number, source):
    symbols = zxingcpp.read_barcodes(image)
    actual = {item.symbology_identifier: item.bytes for item in symbols}
    if actual != expected(number) or len(actual) != len(symbols):
        raise ValueError(f"{source}: {actual}")
    return {item.symbology_identifier: item.position.top_right.x - item.position.top_left.x for item in symbols}


def verify(page, directory):
    total = printed = 0
    for number in (37, 38, 39):
        width, height = (140, 70) if number == 37 else (90, 42)
        for mode in ("code", "canvas"):
            prefix = directory / f"{number}-{mode}"
            for dpi in (203, 300, 600):
                size = (round(width * dpi / 25.4), round(height * dpi / 25.4))
                for engine in ("gdi", "skia"):
                    path = f"{prefix}-{dpi}-{engine}.png"
                    with Image.open(path) as image:
                        if any(abs(a - b) > 1 for a, b in zip(size, image.size)):
                            raise ValueError(f"{path}: {image.size}")
                        total += len(read(image, number, path))
                page.set_viewport_size({"width": size[0], "height": size[1]})
                page.goto(prefix.with_suffix(".svg").resolve().as_uri())
                page.evaluate("document.fonts.ready")
                with Image.open(io.BytesIO(page.screenshot())) as image:
                    total += len(read(image, number, f"{prefix}.svg {dpi}"))
                with pypdfium2.PdfDocument(prefix.with_suffix(".pdf")) as pdf:
                    if len(pdf) != 3 or any(abs(a * 25.4 / 72 - b) > .25
                                            for a, b in zip(pdf[0].get_size(), (width, height))):
                        raise ValueError(f"{prefix}: incorrect label paper or page count")
                    reference = read(pdf[0].render(scale=dpi / 72).to_pil(), number, f"{prefix}.pdf {dpi}")
                    total += len(reference)
                spool = prefix.with_suffix(".print.pdf")
                if spool.exists():
                    with pypdfium2.PdfDocument(spool) as pdf:
                        sheet = pdf[0]
                        w, h = sheet.get_size()
                        # The virtual driver may use A4. Crop unused paper without resampling.
                        crop = (0, max(0, h - (height + 2) * 72 / 25.4), max(0, w - (width + 2) * 72 / 25.4), 0)
                        result = read(sheet.render(scale=dpi / 72, crop=crop).to_pil(), number, f"{spool} {dpi}")
                        if any(abs(result[key] - value) > max(3, value * .02) for key, value in reference.items()):
                            raise ValueError(f"{spool} {dpi}: unexpected scale {result} vs {reference}")
                        printed += len(result)
    print(f"Checked {total} label readings and {printed} virtual print readings at 203, 300 and 600 DPI.")


def check_syntax(directory, library):
    engine = ct.CDLL(str(library.resolve()))
    ptr, string = ct.c_void_p, ct.c_char_p

    def bind(name, result, *args):
        function = getattr(engine, "gs1_encoder_" + name)
        function.argtypes = args
        function.restype = result
        return function

    parse = bind("setDataStr", ct.c_bool, ptr, string)
    extract = bind("getAIdataStr", string, ptr)
    release = bind("free", None, ptr)
    context = bind("init", ptr, ptr)(None)
    if not context:
        raise RuntimeError("Cannot initialize the GS1 syntax engine")
    try:
        for number, fields in (
            (37, b"(00)106141400000000010"),
            (38, b"(01)09520123456788(11)260101(17)271231(10)L000001(21)000001"),
            (39, b"(01)09520123456788(10)L000001(21)000001"),
        ):
            with Image.open(directory / f"{number}-code-300-skia.png") as image:
                symbol = next(s for s in zxingcpp.read_barcodes(image) if s.symbology_identifier != "]E0")
                data = symbol.bytes if number == 39 else b"^" + symbol.bytes.replace(b"\x1d", b"^")
                if not parse(context, data) or extract(context) != fields:
                    raise ValueError(f"GS1 syntax mismatch in sample {number}")
        for name in ("Qr", "DataMatrix"):
            for engine in ("svg", "pdf", "skia", "gdi"):
                with Image.open(directory.parent / f"Gs1DigitalLink{name}.{engine}.png") as image:
                    for index in range(4):
                        x, y = index % 2 * 1600, index // 2 * 1600
                        symbol = zxingcpp.read_barcode(image.crop((x, y, x + 1600, y + 1600)))
                        fields = b"(01)09520123456788(10)A/B%?&(21)00123(11)240229(15)261231(17)271231"
                        if not symbol or not parse(context, symbol.bytes) or extract(context) != fields:
                            raise ValueError(f"GS1 Digital Link mismatch: {name} {engine} {index * 90}")
        print("GS1 syntax engine confirmed three sample field sets and 32 Digital Link readings.")
    finally:
        release(context)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("library", type=Path)
    args = parser.parse_args()
    check_syntax(args.directory, args.library)
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(channel="msedge")
        try:
            verify(browser.new_page(), args.directory)
        finally:
            browser.close()
