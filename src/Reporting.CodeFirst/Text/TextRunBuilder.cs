using Reporting.Common;
using Reporting.Elements;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.CodeFirst;

/// <summary>Configures one inline value in a report definition.</summary>
public sealed class TextRunBuilder : InlineStyleBuilder<TextRunBuilder>
{
    private string? _format;
    private ElementAction? _action;

    private string? _bookmark;
    private EquatableDictionary<string, string> _bindings = EquatableDictionary<string, string>.Empty;

    /// <summary>Names a navigation destination at the first visible fragment.</summary>
    public TextRunBuilder Bookmark(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _bookmark = id;
        return this;
    }

    /// <summary>Evaluates a style, bookmark or action target for each record.</summary>
    public TextRunBuilder Bind(string path, string expression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        if (!TextRun.BindingPaths.Contains(path))
        {
            throw new ArgumentException("Unsupported text run property.", nameof(path));
        }
        _bindings = _bindings.SetItem(path, expression);
        return this;
    }

    internal TextRunBuilder() { }

    /// <summary>Specifies the format applied before measuring the expression result.</summary>
    public TextRunBuilder Format(string format)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(format);
        _format = format;
        return this;
    }

    /// <summary>Associates a navigation action with this run.</summary>
    public TextRunBuilder Action(ElementAction action)
    {
        _action = action ?? throw new ArgumentNullException(nameof(action));
        return this;
    }

    internal TextRun Build(string value, TextRunKind kind)
    {
        var style = new Style(Font: Typeface, ForeColor: Foreground, BackgroundColor: Background, Format: _format);
        return new TextRun(value, style == Style.Default ? null : style, _action)
        {
            Kind = kind,
            Bookmark = _bookmark,
            PropertyExpressions = _bindings,
            AddStyle = Added,
            RemoveStyle = Removed
        };
    }
}
