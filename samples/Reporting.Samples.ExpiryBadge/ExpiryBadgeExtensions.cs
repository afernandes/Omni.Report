using System.Globalization;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Samples.ExpiryBadge;

public static class ExpiryBadgeExtensions
{
    /// <summary>Draws the same literal badge directly on a canvas, without evaluating expressions.</summary>
    public static void ExpiryBadge(this CanvasPage page, Rectangle bounds, DateOnly? expiresOn,
        double angle = 0, BadgeDateFormat format = BadgeDateFormat.Iso, bool showCaption = true)
    {
        var badge = new ExpiryBadgeElement { ExpiresOn = expiresOn, DateFormat = format, ShowCaption = showCaption };
        var label = (LabelElement)badge.CreateVisual(CultureInfo.CurrentCulture);
        var style = TextStyle.Default with
        {
            Angle = angle,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Middle
        };
        page.Context.DrawRectangle(bounds, new PenStyle(Color.FromHex("#334155"), Unit.FromPoint(1)), null);
        page.Context.DrawText(label.Text, bounds, style);
    }

    public static BandContent ExpiryBadge(this BandContent band, DateOnly? expiresOn,
        BadgeDateFormat format = BadgeDateFormat.Iso, bool showCaption = true) =>
        band.Element(new ExpiryBadgeElement { ExpiresOn = expiresOn, DateFormat = format, ShowCaption = showCaption });
}
