using Reporting.Geometry;

namespace Reporting.Rendering;

/// <summary>A measured block that can be placed on a page without a second composition.</summary>
public sealed class CanvasTextBlock
{
    internal CanvasTextBlock(ComposedText content, Rectangle bounds, TextStyle style)
    {
        Bounds = bounds;
        Style = style;
        Content = content with { Lines = content.PositionLines(bounds.Height, style.VerticalAlignment) };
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
                    var rect = part.Bounds with { X = Bounds.X + part.Bounds.X, Y = Bounds.Y + part.Bounds.Y };
                    if (part.BackgroundColor is { } color) context.DrawRectangle(rect, null, new BrushStyle(color));
                    context.DrawText(Content.Text.Substring(part.Start, part.Length), rect, part.Style);
                }
            }
        }
        finally
        {
            context.PopClip();
        }
    }
}
