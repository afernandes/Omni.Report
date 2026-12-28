namespace Reporting.Elements;

/// <summary>Data Matrix and PDF417 character encoding.</summary>
public enum BarcodeTextEncoding
{
    /// <summary>UTF-8.</summary>
    [System.ComponentModel.Description("UTF-8")]
    Utf8,
    /// <summary>Latin-1.</summary>
    [System.ComponentModel.Description("Latin-1")]
    Latin1,
    /// <summary>ASCII.</summary>
    [System.ComponentModel.Description("ASCII")]
    Ascii,
}
