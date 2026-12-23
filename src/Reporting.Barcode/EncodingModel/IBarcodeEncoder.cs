namespace Reporting.Barcode;

/// <summary>Encodes a single value into physical module coordinates, including quiet zones.</summary>
public interface IBarcodeEncoder
{
    string Name { get; }
    BarcodeFamily Family { get; }
    BarcodeGeometry Encode(string value);
}
