using Reporting.Geometry;

namespace Reporting.Rendering.Fluent;

/// <summary>Builds a fixed-width block. Omit height to use the measured height.</summary>
public sealed class CanvasFormattedTextBuilder : CanvasBoxBuilder<CanvasFormattedTextBuilder>
{
    private readonly List<CanvasParagraphBuilder> _paragraphs = [];
    private CanvasParagraphBuilder? _current;
    private TextStyle _style = TextStyle.Default;

    /// <summary>Sets the base text style.</summary>
    public CanvasFormattedTextBuilder Style(TextStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (!QuarterTurn.IsSupported(style.Angle))
        {
            throw new ArgumentException("Formatted text supports only 0, 90, 180 or 270 degrees.", nameof(style));
        }
        _style = style;
        return this;
    }

    /// <summary>Rotates the fixed block clockwise in quarter turns.</summary>
    public CanvasFormattedTextBuilder Angle(double angle) => Style(_style with { Angle = angle });

    /// <summary>Sets the wrapping width in millimeters.</summary>
    public CanvasFormattedTextBuilder Width(double mm) => Size(Unit.FromMm(mm), DrawingBounds.Height);

    /// <summary>Appends exact text without interpreting braces or expressions.</summary>
    public CanvasFormattedTextBuilder Literal(string value, Action<CanvasRunBuilder>? configure = null)
    {
        if (_current is null)
        {
            _current = new CanvasParagraphBuilder();
            _paragraphs.Add(_current);
        }
        _current.Literal(value, configure);
        return this;
    }

    /// <summary>Starts a separate paragraph with its own layout.</summary>
    public CanvasFormattedTextBuilder Paragraph(Action<CanvasParagraphBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var paragraph = new CanvasParagraphBuilder();
        configure(paragraph);
        _paragraphs.Add(paragraph);
        _current = null;
        return this;
    }

    internal CanvasTextBlock Compose(ITextMeasurer measurer)
    {
        if (_paragraphs.Count == 0) throw new InvalidOperationException("Add at least one paragraph or run.");
        if (DrawingBounds.Width <= Unit.Zero || DrawingBounds.Height < Unit.Zero)
        {
            throw new InvalidOperationException("Formatted text requires a positive width and a non-negative height.");
        }
        if (_style.Angle != 0 && DrawingBounds.Height == Unit.Zero)
        {
            throw new InvalidOperationException("Rotated formatted text requires a fixed size.");
        }
        var basis = _style.Angle == 0 ? _style : _style with { Angle = 0 };
        var width = TextRotation.GetLocalBounds(DrawingBounds, _style.Angle).Width;
        var text = new TextComposer(measurer).Compose(_paragraphs.Select(p => p.Resolve(basis)), width, basis);
        var bounds = DrawingBounds.Height == Unit.Zero ? DrawingBounds with { Height = text.Height } : DrawingBounds;
        return new CanvasTextBlock(text, bounds, _style);
    }
}
