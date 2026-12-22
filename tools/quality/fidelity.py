"""Check physical geometry, visible ink and machine-readable data at 254 dpi."""
import argparse
from pathlib import Path
from xml.etree import ElementTree

import pypdfium2
import zxingcpp
from PIL import Image, ImageChops
from playwright.sync_api import sync_playwright


# Coordinates are in tenths of a millimetre. The references do not depend on a
# particular renderer: a defect shared by all four must also fail the check.
SHEETS = {"Label": (1000, 750), "Receipt": (800, 300), "Empty": (800, 54), "Dashboard": (1000, 1000),
          "Symbols": (2100, 2970), "GroupedLabels": (2100, 2970), "GroupedCanvas": (2100, 2970)}
TEXT = {"Label": ["AV fi 0123"], "Dashboard": ["Location", "Amount", "East", "West"],
        "GroupedLabels": ["NORTH DEPOT", "Shelf-0"], "GroupedCanvas": ["NORTH DEPOT", "Shelf-0"]}


def near(actual, expected, tolerance, label):
    if actual is None or any(abs(a - b) > tolerance for a, b in zip(actual, expected, strict=True)):
        raise ValueError(f"{label}: expected {expected} +/- {tolerance}, got {actual}")


def render_vectors(page, root, name, size):
    svg = root / f"{name}.svg"
    view_box = ElementTree.parse(svg).getroot().attrib["viewBox"]
    near(tuple(float(n) * 254 / 72 for n in view_box.split()[2:]), size, 1, f"{name} SVG size")
    page.set_viewport_size({"width": size[0], "height": size[1]})
    page.goto(svg.resolve().as_uri())
    page.evaluate("document.fonts.ready")
    page.screenshot(path=root / f"{name}.svg.png")
    with pypdfium2.PdfDocument(root / f"{name}.pdf") as pdf:
        if len(pdf) != 1:
            raise ValueError(f"{name}: expected one PDF page")
        sheet = pdf[0]
        sheet.render(scale=254 / 72).to_pil().save(root / f"{name}.pdf.png")
        pdf_text = sheet.get_textpage().get_text_bounded()
        svg_text = page.locator("svg").text_content()
        for text in TEXT.get(name, []):
            if text not in pdf_text or text not in svg_text:
                raise ValueError(f"{name}: missing searchable text {text}")


def region(image, box, expected, tolerance, area, label):
    crop = image.crop(box)
    ink = ImageChops.invert(crop.convert("L")).point(lambda value: 255 if value > 35 else 0)
    bounds = ink.getbbox()
    near(bounds, expected, tolerance, label)
    count = ink.histogram()[255]
    if not area[0] <= count <= area[1]:
        raise ValueError(f"{label}: expected ink area in {area}, got {count}")


def check_label(image):
    region(image, (0, 0, *image.size), (18, 18, 982, 732), 2, (85000, 115000), "border")
    region(image, (50, 40, 950, 166), (336, 41, 562, 77), 5, (1900, 3300), "glyphs")
    region(image, (300, 270, 700, 470), (130, 60, 263, 142), 5, (1200, 2400), "rotated watermark")
    region(image, (470, 160, 800, 270), (80, 20, 260, 90), 2, (12100, 13200), "clip")
    region(image, (810, 160, 950, 275), (20, 20, 55, 90), 4, (1900, 2800), "embedded logo")
    for x, rgb in [(150, (64, 64, 64)), (350, (191, 191, 191)), (650, (0, 0, 255)), (850, (255, 127, 127))]:
        near(image.getpixel((x, 210)), rgb, 10, f"fill at x={x}")
    codes = {(code.format, code.text) for code in zxingcpp.read_barcodes(image)}
    expected = {(zxingcpp.BarcodeFormat.Code128, "ABC123"), (zxingcpp.BarcodeFormat.QRCode, "ABC123")}
    if codes != expected:
        raise ValueError(f"Expected Code 128 and QR with payload ABC123, got {codes}")


def check_symbols(image, first_id=0):
    expected = {(fmt, f"{prefix}{first_id + i}", i * 90)
                for i in range(4)
                for fmt, prefix in [(zxingcpp.BarcodeFormat.Code128, "OMNI"),
                                    (zxingcpp.BarcodeFormat.QRCode, "Shelf-")]}
    codes = zxingcpp.read_barcodes(image)
    actual = {(code.format, code.text, code.rotation % 360) for code in codes}
    if len(codes) != len(expected):
        raise ValueError(f"Expected eight symbols, got {len(codes)}: {actual}")
    if actual != expected:
        raise ValueError(f"Missing symbols: {expected - actual}, unexpected symbols: {actual - expected}")


def check_grouped_labels(image):
    check_symbols(image)
    # The top stripe and logo follow the combined turn, not just the outer frame.
    for point in [(300, 158), (1940, 300), (300, 1937), (1111, 1300)]:
        near(image.getpixel(point), (9, 133, 121), 5, "label stripe")
    for x, y in [(262, 282), (1828, 262), (881, 1813), (1235, 1828)]:
        logo = image.crop((x - 65, y - 65, x + 65, y + 65))
        ink = sum(1 for red, green, blue in logo.get_flattened_data()
                  if red < 80 and 60 < green < 150 and 85 < blue < 170)
        if not 1500 <= ink <= 2700:
            raise ValueError(f"Unexpected logo coverage at {(x, y)}: {ink}")


def check_image(name, image):
    # Skia PDF may round its MediaBox to a whole point.
    near(image.size, SHEETS[name], 3, "page size")
    if name == "Label":
        check_label(image)
    elif name in ("GroupedLabels", "GroupedCanvas"):
        check_grouped_labels(image)
    elif name == "Symbols":
        check_symbols(image)
    elif name == "Dashboard":
        region(image, (30, 550, 975, 825), (20, 20, 921, 216), 3, (7000, 15000), "Tablix")
        for x, y in [(300, 350), (700, 300)]:
            near(image.getpixel((x, y)), (194, 65, 12), 5, "chart bars")
        near(image.getpixel((300, 300)), (255, 255, 255), 5, "shorter bar")
    elif name == "Receipt":
        region(image, (0, 0, *image.size), (30, 50, 770, 280), 2, (168000, 174000), "receipt")
    elif ImageChops.invert(image).getbbox():
        raise ValueError("Expected a blank page")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--require-printed", action="store_true",
                        help="Require the virtual printer output for all three symbol sheets.")
    args = parser.parse_args()
    root = args.directory
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(channel="msedge")
        page = browser.new_page()
        for name, size in SHEETS.items():
            render_vectors(page, root, name, size)
            for backend in ("skia", "gdi", "svg", "pdf"):
                path = root / f"{name}.{backend}.png"
                with Image.open(path) as source:
                    image = source.convert("RGB")
                print(f"Checking {path.name} {image.size}", flush=True)
                check_image(name, image)
            printed = root / f"{name}.print.pdf"
            if name in ("Symbols", "GroupedLabels", "GroupedCanvas") and (printed.exists() or args.require_printed):
                with pypdfium2.PdfDocument(printed) as pdf:
                    print(f"Checking {printed.name}", flush=True)
                    if len(pdf) != 1:
                        raise ValueError(f"Expected exactly one printed page in {printed.name}")
                    check_image(name, pdf[0].render(scale=254 / 72).to_pil().convert("RGB"))
        browser.close()


if __name__ == "__main__":
    main()
