namespace Reporting.Barcode;

/// <summary>UTF-8 uses ECI 26 for non-ASCII data. Latin-1 is the default ECC200 character set.</summary>
public enum DataMatrixTextEncoding
{
    Utf8,
    Latin1,
    Ascii
}
