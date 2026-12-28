namespace Reporting.Barcode;

public sealed class Pdf417BarcodeEncoder(Pdf417Options? options = null, bool base64 = false) : IBarcodeEncoder
{
    public string Name => "Pdf417";
    public BarcodeFamily Family => BarcodeFamily.Stacked;
    public BarcodeGeometry Encode(string value) => base64
        ? Pdf417Encoder.EncodeBase64(value, options)
        : Pdf417Encoder.Encode(value, options);
}
