using Reporting.Elements;

namespace Reporting.CodeFirst;

/// <summary>Adjacent inline calls share an implicit paragraph. Explicit paragraphs start a new block.</summary>
public sealed class FormattedTextBuilder
{
    private readonly List<TextParagraphBuilder> _paragraphs = [];
    private TextParagraphBuilder? _current;

    /// <summary>Appends exact text without interpreting braces or expressions.</summary>
    public FormattedTextBuilder Literal(string value, Action<TextRunBuilder>? configure = null)
    {
        Current().Literal(value, configure);
        return this;
    }

    /// <summary>Appends an expression evaluated in the current data scope.</summary>
    public FormattedTextBuilder Expression(string expression, Action<TextRunBuilder>? configure = null)
    {
        Current().Expression(expression, configure);
        return this;
    }

    /// <summary>Appends text containing report placeholders.</summary>
    public FormattedTextBuilder Template(string template, Action<TextRunBuilder>? configure = null)
    {
        Current().Template(template, configure);
        return this;
    }

    /// <summary>Starts a separate paragraph with its own layout.</summary>
    public FormattedTextBuilder Paragraph(Action<TextParagraphBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var paragraph = new TextParagraphBuilder();
        configure(paragraph);
        _paragraphs.Add(paragraph);
        _current = null;
        return this;
    }

    private TextParagraphBuilder Current()
    {
        if (_current is not null) return _current;
        _current = new TextParagraphBuilder();
        _paragraphs.Add(_current);
        return _current;
    }

    /// <summary>Creates an immutable snapshot suitable for a band or a Tablix cell.</summary>
    public TextBoxElement Build()
    {
        if (_paragraphs.Count == 0) throw new InvalidOperationException("Add at least one paragraph or run.");
        return new TextBoxElement
        {
            Expression = string.Empty,
            Paragraphs = new(_paragraphs.Select(p => p.Build()))
        };
    }
}
