namespace Reporting.Barcode;

/// <summary>Registers an ECC200 encoder with fixed sizing and text options.</summary>
public sealed class DataMatrixBarcodeEncoder(DataMatrixOptions? options = null) : IBarcodeEncoder
{
    public string Name => "DataMatrix";
    public BarcodeFamily Family => BarcodeFamily.Matrix;
    public BarcodeGeometry Encode(string value) => DataMatrixEncoder.Encode(value, options);
}
