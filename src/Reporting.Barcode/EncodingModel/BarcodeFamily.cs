namespace Reporting.Barcode;

/// <summary>Linear bars can stretch vertically. Matrix and stacked symbols preserve the encoded aspect ratio.</summary>
public enum BarcodeFamily
{
    Linear,
    Matrix,
    Stacked
}
