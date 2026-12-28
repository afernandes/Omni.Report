namespace Reporting.Barcode;

/// <summary>Estimates print density at the requested physical size. These are preflight heuristics, not scanner certification.</summary>
public sealed record BarcodePrintAnalysis
{
    private BarcodePrintAnalysis() { }

    public required double ModuleMillimeters { get; init; }
    public required double DotsPerModule { get; init; }
    public required double QuietZoneModules { get; init; }
    public required double WidthMillimeters { get; init; }
    public required double HeightMillimeters { get; init; }
    public required bool HasUnusedSpace { get; init; }
    public bool LowResolution => DotsPerModule < 2;
    public int MinimumQuietZoneModules { get; private init; } = 1;
    public bool LowMargin => QuietZoneModules < MinimumQuietZoneModules;

    /// <summary>Pass the outer box in millimeters. The unrotated ink area includes the quiet zone but excludes captions.</summary>
    public static BarcodePrintAnalysis Measure(BarcodeGeometry geometry, BarcodeFamily family,
        double widthMm, double heightMm, int dpi, double angle = 0)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);
        if (angle is not (0 or 90 or 180 or 270)) throw new ArgumentOutOfRangeException(nameof(angle));
        if (!double.IsFinite(widthMm) || widthMm <= 0) throw new ArgumentOutOfRangeException(nameof(widthMm));
        if (!double.IsFinite(heightMm) || heightMm <= 0) throw new ArgumentOutOfRangeException(nameof(heightMm));
        if (geometry.Bars.Count == 0 || !double.IsFinite(geometry.ViewBoxWidth) || geometry.ViewBoxWidth <= 0 ||
            !double.IsFinite(geometry.ViewBoxHeight) || geometry.ViewBoxHeight <= 0)
            throw new ArgumentException("A non-empty symbol with positive dimensions is required.", nameof(geometry));

        bool rotated = angle is 90 or 270;
        if (rotated) (widthMm, heightMm) = (heightMm, widthMm);
        double module = widthMm / geometry.ViewBoxWidth;
        double margin = Math.Min(geometry.Bars.Min(b => b.X),
            geometry.ViewBoxWidth - geometry.Bars.Max(b => b.X + b.Width));
        double width = widthMm, height = heightMm;
        if (family != BarcodeFamily.Linear)
        {
            module = Math.Min(module, heightMm / geometry.ViewBoxHeight);
            width = module * geometry.ViewBoxWidth;
            height = module * geometry.ViewBoxHeight;
            margin = Math.Min(margin, Math.Min(geometry.Bars.Min(b => b.Y),
                geometry.ViewBoxHeight - geometry.Bars.Max(b => b.Y + b.Height)));
        }
        return new()
        {
            ModuleMillimeters = module,
            DotsPerModule = module * dpi / 25.4,
            QuietZoneModules = margin,
            MinimumQuietZoneModules = geometry.Pdf417 is null ? 1 : 2,
            WidthMillimeters = rotated ? height : width,
            HeightMillimeters = rotated ? width : height,
            HasUnusedSpace = width < widthMm * 0.75 || height < heightMm * 0.75
        };
    }
}
