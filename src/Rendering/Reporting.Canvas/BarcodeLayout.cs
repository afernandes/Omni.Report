using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Fits normalized vector modules and an optional caption into a fixed physical box.</summary>
public sealed class BarcodeLayout
{
    private readonly Rectangle _bounds;
    private readonly Rectangle _symbol;
    private readonly double _angle;

    /// <summary>Actual projected symbol bounds including quiet zones but excluding the caption.</summary>
    public Rectangle SymbolBounds => QuarterTurn.Project(_bounds, _angle, _symbol);

    /// <summary>Physical caption area, when there is room for a human-readable strip.</summary>
    public Rectangle? Caption { get; }

    /// <summary>Uses a centered square for QR codes and reserves caption space only for linear symbols.</summary>
    public BarcodeLayout(Rectangle bounds, double angle, bool square, bool showText)
        : this(bounds, angle, square ? (1d, 1d) : null, showText) { }

    /// <summary>Centers a matrix with square modules, including its quiet zone, without stretching it.</summary>
    public static BarcodeLayout Proportional(Rectangle bounds, double angle, double viewBoxWidth, double viewBoxHeight, bool showText = false)
    {
        if (!double.IsFinite(viewBoxWidth) || viewBoxWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(viewBoxWidth));
        if (!double.IsFinite(viewBoxHeight) || viewBoxHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(viewBoxHeight));
        return new(bounds, angle, (viewBoxWidth, viewBoxHeight), showText);
    }

    private BarcodeLayout(Rectangle bounds, double angle, (double Width, double Height)? matrix, bool showText)
    {
        _bounds = bounds;
        _angle = QuarterTurn.Validate(angle);
        var local = TextRotation.GetLocalBounds(bounds, angle);
        var strip = showText ? Math.Min(3.5, local.Height.ToMm() * 0.18) : 0;
        var height = strip > 0.5 ? Unit.FromMm(strip) : Unit.Zero;
        _symbol = local with { Height = local.Height - height };
        if (height > Unit.Zero)
            Caption = QuarterTurn.Project(bounds, angle, new Rectangle(Unit.Zero, _symbol.Height, local.Width, height));
        if (matrix is { } size)
        {
            var scale = Math.Min(local.Width.Mils / size.Width, _symbol.Height.Mils / size.Height);
            var width = checked((int)Math.Round(scale * size.Width));
            var matrixHeight = checked((int)Math.Round(scale * size.Height));
            _symbol = new Rectangle(new Unit((local.Width.Mils - width) / 2),
                new Unit((_symbol.Height.Mils - matrixHeight) / 2), new Unit(width), new Unit(matrixHeight));
            return;
        }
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

    /// <summary>Scales a measured caption down to the reserved strip along the physical page axes.</summary>
    public TextStyle FitCaption(TextStyle style, Size measured)
    {
        if (Caption is not { } strip || measured.Width <= Unit.Zero || measured.Height <= Unit.Zero)
        {
            return style;
        }
        double scale = Math.Min((double)strip.Width.Mils / measured.Width.Mils,
            (double)strip.Height.Mils / measured.Height.Mils);
        return scale < 1 ? style.WithFont(style.Font.WithSize(style.Font.Size * scale)) : style;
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
