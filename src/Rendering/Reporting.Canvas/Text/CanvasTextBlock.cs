using Reporting.Geometry;

namespace Reporting.Rendering;

/// <summary>A measured block that can be placed on a page without a second composition.</summary>
public sealed class CanvasTextBlock
{
    internal CanvasTextBlock(ComposedText content, Rectangle bounds, TextStyle style)
    {
        Bounds = bounds;
        Style = style;
        var localHeight = TextRotation.GetLocalBounds(bounds, style.Angle).Height;
        Content = content with { Lines = content.PositionLines(localHeight, style.VerticalAlignment) };
    }

    /// <summary>Logical text and positioned fragments.</summary>
    public ComposedText Content { get; }
    /// <summary>Absolute rectangle on the page.</summary>
    public Rectangle Bounds { get; }
    /// <summary>Base text style.</summary>
    public TextStyle Style { get; }

    /// <summary>Paints the measured block or records it as one logical operation.</summary>
    public void Draw(IRenderingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context is IComposedTextContext destination)
        {
            destination.DrawFormattedText(this);
            return;
        }
        context.PushClip(Bounds, Unit.Zero);
        try
        {
            foreach (var line in Content.Lines)
            {
                foreach (var part in line.Fragments)
                {
                    var rect = QuarterTurn.Project(Bounds, Style.Angle, part.Bounds);
                    if (part.BackgroundColor is { } color) context.DrawRectangle(rect, null, new BrushStyle(color));
                    context.DrawText(Content.Text.Substring(part.Start, part.Length), rect,
                        Style.Angle == 0 ? part.Style : part.Style with { Angle = Style.Angle });
                }
            }
        }
        finally
        {
            context.PopClip();
        }
    }
}
