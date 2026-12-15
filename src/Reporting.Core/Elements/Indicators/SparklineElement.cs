using Reporting.Common;
using Reporting.Geometry;
using Reporting.Metadata;

namespace Reporting.Elements;

// ─────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// RDL <c>Sparkline</c> — miniature line / bar chart embedded in a cell. Trades full
/// chart fidelity for compactness. Rendered by <c>KpiRenderer</c>.
/// </summary>
public sealed record SparklineElement : ReportElement
{
    /// <summary>Line, column or filled-area form.</summary>
    [PropertyGrid(Category = "Sparkline", Order = 1, Label = "Type")]
    public SparklineKind Kind { get; init; } = SparklineKind.Line;
    /// <summary>Data source providing the trend series. Each row contributes one point.</summary>
    [PropertyGrid(Category = "Sparkline", Order = 4, Label = "Font", Placeholder = "(primary source)")]
    public string? DataSetName { get; init; }
    /// <summary>Expression evaluated per row to produce the value of each point.</summary>
    [PropertyGrid(Category = "Sparkline", Order = 2, Label = "Value", Placeholder = "Fields.Total")]
    public string ValueExpression { get; init; } = "Fields.Value";
    /// <summary>Optional expression labelling each point along the axis. Null leaves points unlabelled.</summary>
    [PropertyGrid(Category = "Sparkline", Order = 3, Label = "Category")]
    public string? CategoryExpression { get; init; }
}
