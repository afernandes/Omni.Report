using Reporting.Common;
using Reporting.Rendering;
using Reporting.Layout.Tabular;

namespace Reporting.Layout.Primitives;

/// <summary>Draws a run of text within <see cref="LayoutPrimitive.Bounds"/> using the given style.</summary>
public sealed record DrawTextPrimitive : LayoutPrimitive
{
    /// <summary>Positioned line ranges in Text. Empty for conventional single-style drawing.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public EquatableArray<ComposedLine> Lines { get; init; }

    /// <summary>Navigation targets indexed by the fragments in Lines.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public EquatableArray<InlineNavigation> Navigation { get; init; }

    /// <summary>Optional detail action resolved for this occurrence of a report cell.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReportDrillthrough? Drillthrough { get; init; }

    /// <summary>Optional table geometry independent of the position of the text inside the cell.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TableCellLayout? TableCell { get; init; }

    /// <summary>The literal text to draw. Already resolved — expressions and formatting ran during layout,
    /// so a backend never evaluates anything.</summary>
    public required string Text { get; init; }

    /// <summary>Layout origin for tabular output. A nested table overrides its containing band.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RowKind? RowRole { get; init; }

    /// <summary>Effective scalar format before rendering, including inline overrides.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ValueFormat { get; init; }

    /// <summary>Culture used to format the scalar during layout.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ValueCultureName { get; init; }

    /// <summary>Original scalar value before display formatting. Null falls back to literal Text.</summary>
    public object? SemanticValue { get; init; }

    /// <summary>Explicit spreadsheet formula supplied by a trusted producer. Never inferred from labels.</summary>
    public string? SpreadsheetFormula { get; init; }

    /// <summary>Font, colour, alignment and wrapping to draw it with.</summary>
    public required TextStyle Style { get; init; }
}
