# Attribution

The linear barcode and QR encoding algorithms in this assembly are ports of
[Radzen.Blazor](https://github.com/radzenhq/radzen-blazor)'s
`RadzenBarcodeEncoder` and `RadzenQREncoder`, originally licensed under MIT.

We chose to port (rather than depend on the NuGet package) because:

1. **Zero dependencies** — the algorithms are pure managed math; pulling a
   2-MB Blazor UI library just for two static classes is overkill.
2. **Decoupled from UI** — Radzen ships these inside a Blazor component
   library. We extract the algorithms so any renderer (Skia, GDI, ESC/POS,
   server-side SVG) can consume them.
3. **Stable surface** — the encoders are deterministic and don't change
   often; vendoring keeps our PDF/PNG snapshots reproducible.

The original Radzen.Blazor MIT license terms are preserved alongside this
notice (see `LICENSE-Radzen.txt`).

## What we kept

- `Code128B`, `Code39`, `Codabar`, `ITF`, `EAN-13`, `EAN-8`, `UPC-A`,
  `ISBN`-as-EAN-13, `ISSN`-as-EAN-13.
- Full QR encoding (versions 1–40, ECC levels L/M/Q/H), Reed-Solomon over
  GF(256), all 8 mask patterns + penalty selection, BCH format/version info.

## What we left out

- `Pharmacode`, `POSTNET`, `RM4SCC`, `MSI/Plessey`, `Telepen` — rare
  symbologies; can be added later if needed.
- QR styling (rounded eyes, custom shapes, embedded logo) — purely a
  rendering concern handled at the renderer layer.
- SVG generation — Radzen's encoders emit SVG strings; ours emit raw
  geometry (`BarcodeRect[]` / `bool[,]`) so the host renderer draws
  natively. This keeps PDF vector-perfect and avoids string parsing.

## Data Matrix ECC200

DataMatrixSymbol.cs and DataMatrixPlacement.cs adapt ZXing's SymbolInfo,
DataMatrixSymbolInfo144 and DefaultPlacement (Copyright 2006 Jeremias Maerki),
under the [Apache License 2.0](LICENSE-ZXing.txt). Changes include the C# port,
region and parity sizing, shape selection and direct vector run generation.
Source: https://github.com/zxing/zxing/tree/master/core/src/main/java/com/google/zxing/datamatrix/encoder

## GS1 Barcode Syntax Dictionary

The AI ranges in Gs1/identifiers.txt and the seven supported descriptors are
derived from [the 2026-01-27 dictionary](https://github.com/gs1/gs1-syntax-dictionary/blob/8ad003f83a4ba6c2179ce15d578fae27d6580909/gs1-syntax-dictionary.txt).
Original SHA-256 (Git blob contents, LF): 6461ece7c03420fb27a3f18163ef9a08694aa4bb2491dea25f63bcdf22451a99.
Changes: extracted identifier ranges, translated selected constraints to C#.
Copyright (c) 2020-2021 BWIPP project, 2020-2021 Zint Project, 2021-2025 GS1 AISBL.
Licensed under Apache-2.0 (see LICENSE-ZXing.txt for the license text).

## PDF417

Copyright 2006 Jeremias Maerki in part, and ZXing Authors in part.
Licensed under Apache-2.0 (see LICENSE-ZXing.txt). ZXing's PDF417.java
was modified from Barcode4J. Pdf417Patterns.cs extracts and flattens the
three clusters. Row indicators and automatic error correction thresholds
follow the corresponding ZXing reference routines.

[ZXing 3.5.3, pinned sources](https://github.com/zxing/zxing/tree/f0f1a94439db0300ff0c4618f4e0a41aa630aeac/core/src/main/java/com/google/zxing/pdf417/encoder).
PDF417.java SHA-256: e5509d5f6e2a10f6b8357e62835c7b9cc9ae09f12b43b90a69b63ddeaad55763.
