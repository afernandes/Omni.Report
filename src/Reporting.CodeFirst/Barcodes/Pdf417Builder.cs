using Reporting.Barcode;
using Reporting.Elements;

namespace Reporting.CodeFirst;

/// <summary>Configures PDF417 properties. Bounds and rotation are applied by the band.</summary>
public sealed class Pdf417Builder
{
    internal BarcodeElement Element { get; private set; }

    internal Pdf417Builder(string expression) => Element = new BarcodeElement
    {
        Expression = expression,
        Symbology = Elements.BarcodeSymbology.Pdf417,
        Bounds = Geometry.Rectangle.Empty
    };

    /// <summary>Sets the number of data columns. Zero selects automatic sizing.</summary>
    public Pdf417Builder Columns(int count) => Set(Element with { Pdf417Columns = count });

    /// <summary>Sets the number of rows. Zero selects automatic sizing.</summary>
    public Pdf417Builder Rows(int count) => Set(Element with { Pdf417Rows = count });

    /// <summary>Sets the row height in modules.</summary>
    public Pdf417Builder RowHeight(int modules) => Set(Element with { Pdf417RowHeight = modules });

    /// <summary>Sets the blank border in modules.</summary>
    public Pdf417Builder QuietZoneModules(int modules) => Set(Element with { QuietZoneModules = modules });

    /// <summary>Sets a correction level or uses the automatic level.</summary>
    public Pdf417Builder ErrorCorrection(Pdf417ErrorCorrectionLevel level) =>
        Set(Element with { Pdf417ErrorCorrection = (int)level });

    /// <summary>Selects the PDF417 compaction algorithm.</summary>
    public Pdf417Builder Compaction(Pdf417Compaction mode) =>
        Set(Element with { Pdf417Compaction = (BarcodeCompaction)mode });

    /// <summary>Sets the character encoding for text input.</summary>
    public Pdf417Builder TextEncoding(BarcodeTextEncoding encoding) => Set(Element with { TextEncoding = encoding });

    /// <summary>Interprets the expression as canonical Base64 instead of text.</summary>
    public Pdf417Builder Base64() => Set(Element with { InputMode = BarcodeInputMode.Base64 });

    private Pdf417Builder Set(BarcodeElement element)
    {
        Element = element;
        return this;
    }
}
