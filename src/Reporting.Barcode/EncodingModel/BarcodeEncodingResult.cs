namespace Reporting.Barcode;

/// <summary>Either a usable symbol or a stable failure code without payload data.</summary>
public sealed class BarcodeEncodingResult
{
    internal BarcodeEncodingResult(BarcodeGeometry geometry, BarcodeFamily family, string? digitalLinkUri = null)
    {
        Geometry = geometry;
        Family = family;
        DigitalLinkUri = digitalLinkUri;
    }

    public BarcodeEncodingResult(string code, string message)
    {
        ErrorCode = code;
        ErrorMessage = message;
    }

    public string? DigitalLinkUri { get; }
    public BarcodeGeometry? Geometry { get; }
    public BarcodeFamily? Family { get; }
    public string? ErrorCode { get; }
    public string? ErrorMessage { get; }
}
