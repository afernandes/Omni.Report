"""Check the ECC200 module fixtures with the independent ZXing-C++ reader."""
import argparse
from pathlib import Path

import zxingcpp
from PIL import Image
from playwright.sync_api import sync_playwright

from fidelity import render_vectors


def verify_gs1(page, directory):
    expected = b"010952012345678810ABC1\x1d2112345"
    uri = (b"https://example.org/01/09520123456788/10/A%2FB%25%3F%26/21/00123"
           b"?11=240229&15=261231&17=271231")
    cases = (("Gs1Code128", "]C1", zxingcpp.BarcodeFormat.Code128, expected),
             ("Gs1DataMatrix", "]d2", zxingcpp.BarcodeFormat.DataMatrix, expected),
             ("Gs1DigitalLinkDataMatrix", "]d1", zxingcpp.BarcodeFormat.DataMatrix, uri),
             ("Gs1DigitalLinkQr", "]Q1", zxingcpp.BarcodeFormat.QRCode, uri))
    for name, aim, kind, payload in cases:
        render_vectors(page, directory, name, (3200, 3200))
        for engine in ("svg", "pdf", "skia", "gdi"):
            with Image.open(directory / f"{name}.{engine}.png") as sheet:
                for index in range(4):
                    x, y = index % 2 * 1600, index // 2 * 1600
                    crop = sheet.crop((x, y, x + 1600, y + 1600))
                    codes = zxingcpp.read_barcodes(crop, formats=kind)
                    if (len(codes) != 1 or codes[0].symbology_identifier != aim
                            or codes[0].bytes != payload or codes[0].rotation % 360 != index * 90):
                        actual = [(c.symbology_identifier, c.bytes, c.rotation) for c in codes]
                        raise ValueError(f"{name}.{engine} at {index * 90} degrees: {actual}")
    print("Verified 64 GS1 readings including AIM, separators and rotation.")


def verify(directory):
    sides = [10, 12, 14, 16, 18, 20, 22, 24, 26, 32, 36, 40, 44, 48, 52, 64, 72, 80, 88, 96, 104, 120, 132, 144]
    cases = {f"{n}x{n}": b"A12" for n in sides}
    cases.update({name: b"A12" for name in ("18x8", "32x8", "26x12", "36x12", "36x16", "48x16")})
    cases.update(utf8="Café 東京".encode(), latin1="Ação".encode("latin1"), digits=b"7" * 3116)
    for length in (1, 249, 250, 1555, 1556):
        cases[f"binary-{length}"] = bytes(i % 256 for i in range(length))
    for name, expected in cases.items():
        with Image.open(directory / f"{name}.pgm") as source:
            image = source.resize((source.width * 6, source.height * 6), Image.Resampling.NEAREST)
            for angle in (0, 90, 180, 270):
                codes = zxingcpp.read_barcodes(image.rotate(-angle, expand=True),
                                               formats=zxingcpp.BarcodeFormat.DataMatrix)
                if len(codes) != 1 or codes[0].bytes != expected or codes[0].rotation % 360 != angle:
                    raise ValueError(f"Incorrect ECC200 data or rotation in {name} at {angle} degrees")
                if name == "utf8" and codes[0].text != expected.decode():
                    raise ValueError("UTF-8 ECI was not preserved")
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(channel="msedge")
        try:
            render_vectors(browser.new_page(), directory, "Matrix", (2000, 2000))
            verify_gs1(browser.new_page(), directory)
        finally:
            browser.close()
    for engine, side, payload in (("canvas-skia", 500, b"A12"), ("canvas-gdi", 500, b"A12"),
                                  ("Matrix.svg", 1000, b"0012"), ("Matrix.pdf", 1000, b"0012")):
        with Image.open(directory / f"{engine}.png") as page:
            for index in range(4):
                x, y = index % 2 * side, index // 2 * side
                crop = page.crop((x, y, x + side, y + side))
                codes = zxingcpp.read_barcodes(crop, formats=zxingcpp.BarcodeFormat.DataMatrix)
                if len(codes) != 1 or codes[0].bytes != payload or codes[0].rotation % 360 != index * 90:
                    raise ValueError(f"Incorrect rendered symbol in {engine} at {index * 90} degrees")
    print(f"Verified {len(cases)} ECC200 fixtures and four outputs at four angles.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    verify(parser.parse_args().directory)
