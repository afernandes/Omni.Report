namespace Reporting.Rendering.Fluent;

/// <summary>Only resolved values are accepted by the drawing layer.</summary>
public sealed class CanvasParagraphBuilder : ParagraphBuilder<CanvasParagraphBuilder>
{
    private readonly List<(string Value, CanvasRunBuilder Run)> _runs = [];

    internal CanvasParagraphBuilder() { }

    /// <summary>Appends exact text without interpreting braces or expressions.</summary>
    public CanvasParagraphBuilder Literal(string value, Action<CanvasRunBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        var run = new CanvasRunBuilder();
        configure?.Invoke(run);
        _runs.Add((value, run));
        return this;
    }

    internal ResolvedParagraph Resolve(TextStyle style) => new(
        _runs.Select(pair => pair.Run.Resolve(pair.Value, style)).ToArray(),
        Alignment ?? style.HorizontalAlignment, Indent, Before, After, Spacing, Marker);
}
