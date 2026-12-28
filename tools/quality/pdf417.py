"""Verify full PDF417 vectors independently of the managed encoder."""
import argparse
from pathlib import Path

from PIL import Image
import zxingcpp


def verify(directory):
    cases = {f"level-{level}": b"SHIP-0001 / Dock 42" for level in range(9)}
    cases.update(transition=b"aBCD zYz A1b2 .1-A A", fallback=b"a1" * 500)
    cases.update(fixed=b"AB", mixed="HELLOé12345678901234567890Mixed 中文 00001".encode(),
                 latin=b"Caf\xe9", utf8="São Paulo 東京 🚚".encode(), ascii=bytes(range(32, 127)) + b"\r\n\t",
                 base64=b"\x00\xff\x01")
    for length in (1, 5, 6, 7, 11, 12, 13, 256):
        cases[f"bytes-{length}"] = bytes(range(length))
    for length in (1, 13, 43, 44, 45, 88, 89):
        cases[f"digits-{length}"] = b"0" * (length - 1) + b"7"
    for name, expected in cases.items():
        with Image.open(directory / f"{name}.pgm") as image:
            for angle in (0, 90, 180, 270):
                codes = zxingcpp.read_barcodes(image.rotate(-angle, expand=True), formats=zxingcpp.BarcodeFormat.PDF417)
                if len(codes) != 1 or codes[0].bytes != expected or codes[0].rotation % 360 != angle:
                    raise ValueError(f"{name} at {angle}: {[(c.bytes, c.rotation) for c in codes]}")
    print(f"Verified {len(cases)} full PDF417 fixtures at four angles.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    verify(parser.parse_args().directory)
