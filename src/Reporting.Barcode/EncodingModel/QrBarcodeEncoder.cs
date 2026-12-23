namespace Reporting.Barcode;

/// <summary>Adapts QR to the common encoder contract with a four-module quiet zone.</summary>
public sealed class QrBarcodeEncoder(QrErrorCorrection correction = QrErrorCorrection.Medium) : IBarcodeEncoder
{
    public string Name => "QrCode";
    public BarcodeFamily Family => BarcodeFamily.Matrix;
    public BarcodeGeometry Encode(string value) => QrEncoder.ToGeometry(QrEncoder.EncodeUtf8(value, correction));
}
