using Reporting.Barcode;

var symbol = Pdf417Encoder.Encode("OMNI-SHIP-000001", new() { Columns = 4, Rows = 12 });
if (symbol.Pdf417 is not { Columns: 4, Rows: 12 } || symbol.Bars.Count() != 396)
    throw new InvalidDataException("Unexpected PDF417 grid.");
