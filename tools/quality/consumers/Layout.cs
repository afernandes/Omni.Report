using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;

var label = new BarcodeElement
{
    Expression = "Fields.Tracking",
    Symbology = BarcodeSymbology.Pdf417,
    Bounds = new Rectangle(0.Mm(), 0.Mm(), 80.Mm(), 32.Mm())
};
var symbol = BarcodeInspector.Encode(label, "OMNI-SHIP-000001");
if (symbol.Geometry?.Pdf417 is not { Columns: 2, Rows: 10, QuietZoneModules: 2 })
    throw new InvalidDataException("Unexpected automatic PDF417 grid.");
