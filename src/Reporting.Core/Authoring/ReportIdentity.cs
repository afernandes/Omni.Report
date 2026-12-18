using Reporting.Common;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Authoring;

/// <summary>Reusable visual identity for receipts, labels and invoices. Logos are embedded in the document.</summary>
public sealed record ReportIdentity(string FontFamily = "Arial", Color? Accent = null,
    ReportPresentation Presentation = ReportPresentation.Corporate, EquatableArray<byte> Logo = default)
{
    internal bool Compact => Presentation == ReportPresentation.Compact;
    internal int LineMm => Compact ? 5 : 6;

    internal EquatableDictionary<string, Style> Styles(Color? fallback)
    {
        var ink = Accent ?? fallback ?? Color.FromRgb(35, 78, 121);
        var economical = Presentation == ReportPresentation.Economical;
        var text = ink.R * 299 + ink.G * 587 + ink.B * 114 >= 145000 ? Color.Black : Color.White;
        var heading = new Style(Font: new(FontFamily, Compact ? 9 : 10, FontStyle.Bold),
            ForeColor: economical ? Color.Black : text, BackgroundColor: economical ? null : ink,
            VerticalAlignment: VerticalAlignment.Middle,
            Padding: new Thickness(Unit.FromMm(0.8), Unit.Zero, Unit.FromMm(0.8), Unit.Zero));
        return new(new Dictionary<string, Style>
        {
            ["Heading"] = heading,
            ["Body"] = new(Font: new(FontFamily, Compact ? 8 : 10), ForeColor: Color.Black),
            ["Total"] = heading with { HorizontalAlignment = HorizontalAlignment.Right }
        });
    }
}
