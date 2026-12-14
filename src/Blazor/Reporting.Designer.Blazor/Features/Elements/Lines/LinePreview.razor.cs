using System.Globalization;
using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

public partial class LinePreview
{
    // Percentages follow the live drag rectangle without waiting for a server round trip.
    private static readonly Rectangle PercentBounds = new(Unit.Zero, Unit.Zero, new Unit(100), new Unit(100));

    [Parameter] public Rectangle Bounds { get; set; }
    [Parameter] public LineDirection Direction { get; set; }
    [Parameter, EditorRequired] public BorderSide Pen { get; set; } = BorderSide.None;
    [Parameter] public ReportPalette? Palette { get; set; }
    [Parameter, EditorRequired] public double PixelsPerMillimeter { get; set; }

    private Point From { get; set; }
    private Point To { get; set; }
    private string Stroke => ColorCssConverter.Css(Pen.Color.Resolve(Palette));
    private double Pixels => Pen.Thickness.ToMm() * PixelsPerMillimeter;
    private string Width => Pixels.ToString(CultureInfo.InvariantCulture);
    private string? DashArray => Pen.Style switch
    {
        BorderLineStyle.Dashed => FormattableString.Invariant($"{6 * Pixels} {4 * Pixels}"),
        BorderLineStyle.Dotted => FormattableString.Invariant($"{Pixels} {2 * Pixels}"),
        BorderLineStyle.DashDot => FormattableString.Invariant($"{6 * Pixels} {2 * Pixels} {Pixels} {2 * Pixels}"),
        _ => null
    };

    protected override void OnParametersSet()
    {
        var (from, to) = LineGeometry.Endpoints(PercentBounds, Direction);
        From = CenterCollapsedAxes(from);
        To = CenterCollapsedAxes(to);
    }

    private Point CenterCollapsedAxes(Point point) => new(
        Bounds.Width == Unit.Zero ? new Unit(50) : point.X,
        Bounds.Height == Unit.Zero ? new Unit(50) : point.Y);

    private static string Percent(Unit coordinate) => $"{coordinate.Mils}%";
}
