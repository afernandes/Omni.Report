using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Fits normalized vector modules and an optional caption into a fixed physical box.</summary>
public sealed class BarcodeLayout
{
    private readonly Rectangle _bounds;
    private readonly Rectangle _symbol;
    private readonly double _angle;

    /// <summary>Physical caption area, when there is room for a human-readable strip.</summary>
    public Rectangle? Caption { get; }

    /// <summary>Uses a centered square for QR codes and reserves caption space only for linear symbols.</summary>
    public BarcodeLayout(Rectangle bounds, double angle, bool square, bool showText)
    {
        _bounds = bounds;
        _angle = QuarterTurn.Validate(angle);
        var local = TextRotation.GetLocalBounds(bounds, angle);
        if (square)
        {
            var side = local.Width < local.Height ? local.Width : local.Height;
            _symbol = new Rectangle(new Unit((local.Width.Mils - side.Mils) / 2),
                new Unit((local.Height.Mils - side.Mils) / 2), side, side);
            return;
        }
        var strip = showText ? Math.Min(3.5, local.Height.ToMm() * 0.18) : 0;
        var height = strip > 0.5 ? Unit.FromMm(strip) : Unit.Zero;
        _symbol = local with { Height = local.Height - height };
        if (height > Unit.Zero)
            Caption = QuarterTurn.Project(bounds, angle, new Rectangle(Unit.Zero, _symbol.Height, local.Width, height));
    }

    /// <summary>Projects shared edges once per coordinate to avoid seams between adjacent modules.</summary>
    public IEnumerable<Rectangle> Project(IEnumerable<(double Left, double Top, double Right, double Bottom)> bars)
    {
        Unit X(double value) => new(checked((int)Math.Round(value * _symbol.Width.Mils)));
        Unit Y(double value) => new(checked((int)Math.Round(value * _symbol.Height.Mils)));
        foreach (var bar in bars)
        {
            var x = X(bar.Left);
            var y = Y(bar.Top);
            var rect = new Rectangle(_symbol.X + x, _symbol.Y + y, X(bar.Right) - x, Y(bar.Bottom) - y);
            yield return QuarterTurn.Project(_bounds, _angle, rect);
        }
    }

    /// <summary>Centers the caption along the reading axis.</summary>
    public TextStyle CaptionStyle(TextStyle style) => style with
    {
        Angle = _angle,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Middle,
        WordWrap = false
    };
}
