namespace Reporting.Layout.Tabular;

/// <summary>Authorized logical values independent of any report page or spreadsheet library.</summary>
public sealed record AnalysisTable(string Name, string CultureName, IReadOnlyList<string> Headers,
    IReadOnlyList<string?> Formats, IReadOnlyList<IReadOnlyList<object?>> Rows)
{
    /// <summary>Optional zero-based, already authorized grouping key in the exported records.</summary>
    public int? GroupColumn { get; init; }
}
