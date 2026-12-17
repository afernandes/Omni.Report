using Reporting.Elements;
using Reporting.Rendering.Fluent;

namespace Reporting.CodeFirst;

/// <summary>Builds an ordered paragraph of literal and calculated values.</summary>
public sealed class TextParagraphBuilder : ParagraphBuilder<TextParagraphBuilder>
{
    private readonly List<TextRun> _runs = [];

    internal TextParagraphBuilder() { }

    /// <summary>Appends exact text without interpreting braces or expressions.</summary>
    public TextParagraphBuilder Literal(string value, Action<TextRunBuilder>? configure = null)
        => Add(value, TextRunKind.Literal, configure);

    /// <summary>Appends an expression evaluated in the current data scope.</summary>
    public TextParagraphBuilder Expression(string expression, Action<TextRunBuilder>? configure = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        return Add(expression, TextRunKind.Expression, configure);
    }

    /// <summary>Appends text containing report placeholders.</summary>
    public TextParagraphBuilder Template(string template, Action<TextRunBuilder>? configure = null)
        => Add(template, TextRunKind.Template, configure);

    private TextParagraphBuilder Add(string value, TextRunKind kind, Action<TextRunBuilder>? configure)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new TextRunBuilder();
        configure?.Invoke(builder);
        _runs.Add(builder.Build(value, kind));
        return this;
    }

    internal TextParagraph Build() => new(new(_runs.ToArray()), Alignment, Indent, Before, After, Spacing, Marker);
}
