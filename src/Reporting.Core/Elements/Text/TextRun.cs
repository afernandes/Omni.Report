using Reporting.Common;
using Reporting.Styling;

namespace Reporting.Elements;

/// <summary>Inline text with optional style overrides, value interpretation and interaction.</summary>
public sealed record TextRun([property: System.ComponentModel.Localizable(true)] string Value, Style? Style = null, ElementAction? Action = null)
{
    /// <summary>Optional destination in the document map.</summary>
    public string? Bookmark { get; init; }

    /// <summary>Expressions evaluated in the record context before measuring the run.</summary>
    public EquatableDictionary<string, string> PropertyExpressions { get; init; } = EquatableDictionary<string, string>.Empty;

    /// <summary>Bindable paths shared by the visual and fluent authors.</summary>
    public static IReadOnlyList<string> BindingPaths { get; } = Array.AsReadOnly<string>(
        ["Style.ForeColor", "Style.BackgroundColor", "Style.Font.Family", "Style.Font.Size",
         "Style.Font.Style", "Style.Format", "Action.Target", "Bookmark"]);

    /// <summary>How to interpret Value before layout. Templates retain the existing placeholder syntax.</summary>
    public TextRunKind Kind { get; init; }

    /// <summary>Style flags to enable on the inherited or explicitly supplied font.</summary>
    public FontStyle AddStyle { get; init; }

    /// <summary>Style flags to remove after inheritance.</summary>
    public FontStyle RemoveStyle { get; init; }
}
