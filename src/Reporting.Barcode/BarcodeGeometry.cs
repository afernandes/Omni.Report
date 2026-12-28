namespace Reporting.Barcode;

/// <summary>The complete vector geometry of an encoded barcode.</summary>
/// <param name="Bars">Every dark bar as a rectangle in module units.</param>
/// <param name="ViewBoxWidth">Total width (modules) including quiet zone on both sides.</param>
/// <param name="ViewBoxHeight">Total height (modules) — typically the bar height.</param>
/// <param name="Checksum">Computed check digit/character, or an empty string when the
/// symbology has no checksum. Useful for displaying the human-readable text strip.</param>
public sealed record BarcodeGeometry(
    IReadOnlyList<BarcodeRect> Bars,
    double ViewBoxWidth,
    double ViewBoxHeight,
    string Checksum)
{
    /// <summary>Encoded payload size including mode and encoding indicators, before padding.</summary>
    public int? DataCodewords { get; init; }

    /// <summary>Available payload words excluding correction and mandatory overhead.</summary>
    public int? Capacity { get; init; }

    public Pdf417Dimensions? Pdf417 { get; init; }

    /// <summary>Projects module edges into the unit square, including encoded quiet zones.</summary>
    public IEnumerable<(double Left, double Top, double Right, double Bottom)> NormalizedBars()
    {
        foreach (var bar in Bars)
            yield return (bar.X / ViewBoxWidth, bar.Y / ViewBoxHeight,
                (bar.X + bar.Width) / ViewBoxWidth, (bar.Y + bar.Height) / ViewBoxHeight);
    }
}
