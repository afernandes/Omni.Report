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

    private readonly BarcodeSymbology _symbology = BarcodeSymbology.Code128;

    /// <summary>Sets the carrier and its defaults. Apply explicit caption and margin overrides afterwards.</summary>
    public BarcodeSymbology Symbology
    {
        get => _symbology;
        init
        {
            if (value != _symbology && (value == BarcodeSymbology.Pdf417 || _symbology == BarcodeSymbology.Pdf417))
            {
                ShowText = value != BarcodeSymbology.Pdf417;
                QuietZoneModules = value == BarcodeSymbology.Pdf417 ? 2 : 1;
            }
            _symbology = value;
        }
    }

    /// <summary>Expression yielding the barcode value (digits, alphanumeric, URL, …).</summary>
    public required string Expression { get; init; }

    /// <summary>Display a human-readable caption. PDF417 captions are opt-in.</summary>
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

    /// <summary>Blank modules on each side of the symbol.</summary>
    public int QuietZoneModules { get; init; } = 1;

    /// <summary>Character encoding for Data Matrix and PDF417 text.</summary>
    public BarcodeTextEncoding TextEncoding { get; init; } = BarcodeTextEncoding.Utf8;

    /// <summary>Data rows, or zero for automatic selection.</summary>
    public int Pdf417Rows { get; init; } = 0;

    /// <summary>Data columns, or zero for automatic selection.</summary>
    public int Pdf417Columns { get; init; } = 0;

    /// <summary>Height of one row in modules.</summary>
    public int Pdf417RowHeight { get; init; } = 3;

    /// <summary>Correction level from zero to eight, or -1 for automatic selection.</summary>
    public int Pdf417ErrorCorrection { get; init; } = -1;

    /// <summary>PDF417 compaction mode.</summary>
    public BarcodeCompaction Pdf417Compaction { get; init; } = BarcodeCompaction.Auto;

    /// <summary>Text or explicit Base64 binary transport for PDF417.</summary>
    public BarcodeInputMode InputMode { get; init; } = BarcodeInputMode.Text;
}
