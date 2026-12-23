namespace Reporting.Barcode;

/// <summary>Adapts a linear symbology to the common encoder contract.</summary>
public sealed class LinearBarcodeEncoder(BarcodeSymbology symbology) : IBarcodeEncoder
{
    public string Name { get; } = symbology.ToString();
    public BarcodeFamily Family => BarcodeFamily.Linear;
    public BarcodeGeometry Encode(string value) => Barcode1DEncoder.Encode(symbology, value);
}
