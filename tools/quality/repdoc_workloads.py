"""Verify the physical output of the REPDOC sales and dispatch benchmarks."""
import argparse
import hashlib
import json
import zipfile
from collections import Counter
from decimal import Decimal
from pathlib import Path

import pypdfium2

from fidelity import check_symbols


def measure_resources(path):
    """Count exact candidates in trusted benchmark packages without changing the wire format."""
    resources = {key: Counter() for key in ("image", "style", "batch", "primitive")}

    def count(kind, value):
        data = json.dumps(value, separators=(",", ":"), sort_keys=True).encode()
        resources[kind][hashlib.sha256(data).digest()] += 1

    with zipfile.ZipFile(path) as package:
        for name in package.namelist():
            if not name.startswith("pages/"):
                continue
            for item in json.loads(package.read(name))["primitives"]:
                if isinstance(item, list):
                    count("batch", item)
                    continue
                count("primitive", item)
                if "data" in item:
                    count("image", item["data"])
                if "style" in item:
                    count("style", item["style"])
    print(json.dumps({key: {"total": sum(items.values()), "distinct": len(items)}
                      for key, items in resources.items()}))


def money(amount):
    return f"{amount:.2f}".replace(".", ",")


def check_sales(path, rows):
    with pypdfium2.PdfDocument(path) as pdf:
        if len(pdf) != (rows + 24) // 25:
            raise ValueError(f"Unexpected page count in {path}")
        for index in range(len(pdf)):
            expected = [f"Store {index + 1}"]
            subtotal = Decimal(0)
            for order in range(index * 25 + 1, min(rows, (index + 1) * 25) + 1):
                amount = Decimal((395 + order % 991 * 13) * (1 + order % 7)) / 100
                subtotal += amount
                expected.append(f"Order {order} | SKU-{order % 347:04} | BRL {money(amount)}")
            expected.append(f"Subtotal BRL {money(subtotal)}")
            page = pdf[index]
            actual = page.get_textpage().get_text_bounded().splitlines()
            if actual != expected:
                raise ValueError(f"Unexpected sales data in {path} on page {index + 1}")
            page.close()
    print(f"Verified {rows} orders and their subtotals in {path}")


def check_labels(path, sheets):
    with pypdfium2.PdfDocument(path) as pdf:
        if len(pdf) != sheets:
            raise ValueError(f"Unexpected page count in {path}")
        for index in range(sheets):
            page = pdf[index]
            image = page.render(scale=254 / 72).to_pil().convert("RGB")
            try:
                check_symbols(image, first_id=index * 4 + 1)
            except ValueError as error:
                raise ValueError(f"Page {index + 1}: {error}") from error
            page.close()
            if (index + 1) % 100 == 0:
                print(f"Checked {index + 1} of {sheets} sheets", flush=True)
    print(f"Verified {sheets * 8} symbols in {path}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["sales", "labels"])
    parser.add_argument("size", type=int, help="Sales rows or label sheets")
    parser.add_argument("pdf", type=Path)
    parser.add_argument("--package", type=Path, help="Profile repeated content in a local benchmark fixture")
    args = parser.parse_args()
    if args.package:
        measure_resources(args.package)
    if args.size <= 0:
        parser.error("Size must be positive.")
    (check_sales if args.mode == "sales" else check_labels)(args.pdf, args.size)
