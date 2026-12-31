using Reporting.Common;
using Reporting.Metadata;
using Reporting.Styling;

namespace Reporting.Elements;

/// <summary>RDL <c>Chart</c> — a data visualisation of one or more <see cref="ChartSeries"/> rendered by
/// <c>ChartRenderer</c>, with a configurable <see cref="Kind"/>, optional title, and legend.</summary>
public sealed record ChartElement : ReportElement
{
    /// <summary>The plot type. Determines which of the series expressions are honoured.</summary>
    [PropertyGrid(Category = "Chart", Order = 1, Label = "Type")]
    public ChartKind Kind { get; init; } = ChartKind.Bar;

    /// <summary>Optional caption drawn above the plot area. Null draws no title.</summary>
    [PropertyGrid(Category = "Chart", Order = 2, Label = "Title")]
    [System.ComponentModel.Localizable(true)]
    public string? Title { get; init; }

    /// <summary>Whether to draw the series legend.</summary>
    [PropertyGrid(Category = "Chart", Order = 3, Label = "Legend")]
    public bool ShowLegend { get; init; } = true;

    /// <summary>The series plotted. An empty collection renders an empty plot area.</summary>
    [PropertyGrid(Category = "Chart", Order = 4, Label = "Series", Editor = "list")]
    public EquatableArray<ChartSeries> Series { get; init; } = EquatableArray<ChartSeries>.Empty;

    /// <summary>Optional category axis title displayed within the component bounds.</summary>
    [PropertyGrid(Category = "Chart", Order = 5, Label = "Category axis title")]
    [System.ComponentModel.Localizable(true)]
    public string? CategoryAxisTitle { get; init; }

    /// <summary>Optional value axis title displayed within the component bounds.</summary>
    [PropertyGrid(Category = "Chart", Order = 6, Label = "Value axis title")]
    [System.ComponentModel.Localizable(true)]
    public string? ValueAxisTitle { get; init; }
}
