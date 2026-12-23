using Reporting.Metadata;

namespace Reporting.Elements;

/// <summary>Renders a barcode whose value comes from the evaluated <see cref="Expression"/>.
/// Vector output — the encoder produces module-unit geometry; the renderer scales it
/// into the element bounds.</summary>
[TextStyled]
public sealed record BarcodeElement : RotatableElement
{
    /// <summary>Explicit GS1 settings. Null keeps plain content.</summary>
    public Gs1Definition? Gs1 { get; init; }

    /// <summary>Which symbology to render.</summary>
    public BarcodeSymbology Symbology { get; init; } = BarcodeSymbology.Code128;

    /// <summary>Expression yielding the barcode value (digits, alphanumeric, URL, …).</summary>
    public required string Expression { get; init; }

    /// <summary>If true (default), draw the human-readable text below the symbol.
    /// Applies to linear symbols only.</summary>
    public bool ShowText { get; init; } = true;

    /// <summary>For QR only: error-correction level. Higher = larger symbol but more
    /// damage tolerance. Default <see cref="QrEccLevel.Medium"/> is the sweet spot.</summary>
    public QrEccLevel QrEcc { get; init; } = QrEccLevel.Medium;

    /// <summary>Shape of an ECC200 symbol.</summary>
    public BarcodeMatrixShape MatrixShape { get; init; } = BarcodeMatrixShape.Auto;

    /// <summary>Symbol width in modules, excluding quiet zones. Zero selects automatic sizing.</summary>
    public int MatrixColumns { get; init; } = 0;

    /// <summary>Symbol height in modules, excluding quiet zones. Zero selects automatic sizing.</summary>
    public int MatrixRows { get; init; } = 0;

    /// <summary>Blank modules on each side of a Data Matrix symbol.</summary>
    public int QuietZoneModules { get; init; } = 1;

    /// <summary>Character encoding for Data Matrix text.</summary>
    public BarcodeTextEncoding TextEncoding { get; init; } = BarcodeTextEncoding.Utf8;
}
