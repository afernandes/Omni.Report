using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting.Colors;

/// <summary>Static estimate for solid colors. Data-dependent paint is left to preview.</summary>
internal readonly record struct TextContrast(double Ratio, double Minimum)
{
    internal bool Low => Ratio < Minimum;

    internal static TextContrast? Evaluate(ReportDefinitionViewModel report, BandViewModel band, ElementViewModel item, ReportPalette? palette = null)
    {
        if (item.Kind is not (DesignerElementKind.Label or DesignerElementKind.TextBox) ||
            !item.IsVisible || item.ParentElement is not null || item.ConditionalFormats.Count != 0 ||
            item.Content.TextRuns.Count != 0 || item.HasBackgroundImage || item.PropertyExpressions.Keys.Any(path =>
                path == "Style" || path.StartsWith("Style.", StringComparison.Ordinal)))
        {
            return null;
        }

        var style = report.DesignColors(item);
        if (style.BackgroundImage is not null || style.BackgroundGradient != BackgroundGradientType.None)
        {
            return null;
        }
        var fill = (style.BackgroundColor ?? style.BackgroundGradientEndColor ?? Color.Transparent).Resolve(palette);
        if (fill.A != 255 && (band.PropertyExpressions.ContainsKey("BackgroundColor") || report.PageSetup.Watermark is not null))
        {
            return null;
        }

        var size = item.IsFontInherited && style.Font is { } font ? font.Size : item.FontSize;
        var bold = item.IsFontInherited && style.Font is { } inherited ? inherited.Style.HasFlag(FontStyle.Bold) : item.IsBold;
        var ratio = Calculate((style.ForeColor ?? Color.Black).Resolve(palette), fill, (band.BackgroundColor ?? Color.White).Resolve(palette));
        return new(ratio, size >= 18 || (bold && size >= 14) ? 3 : 4.5);
    }

    internal static double Calculate(Color text, Color fill, Color band)
    {
        static double Over(double front, double back, byte alpha) => back + (front - back) * (alpha / 255d);
        static double Linear(double channel)
        {
            var value = channel / 255;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        double Channel(byte foreground, byte background, byte paper, bool includeText)
        {
            var surface = Over(background, Over(paper, 255, band.A), fill.A);
            return Linear(includeText ? Over(foreground, surface, text.A) : surface);
        }

        double Luminance(bool includeText) =>
            0.2126 * Channel(text.R, fill.R, band.R, includeText) +
            0.7152 * Channel(text.G, fill.G, band.G, includeText) +
            0.0722 * Channel(text.B, fill.B, band.B, includeText);

        var ink = Luminance(true);
        var surface = Luminance(false);
        return (Math.Max(ink, surface) + 0.05) / (Math.Min(ink, surface) + 0.05);
    }
}
