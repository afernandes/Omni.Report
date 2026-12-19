using Reporting.Common;

namespace Reporting.Data;

/// <summary>Author-selected columns for one named detail dataset. Contains no values or permissions.</summary>
public sealed record AnalysisProjection(string Name, string DataSetName, EquatableArray<AnalysisColumn> Columns)
{
    /// <summary>Optional zero-based grouping key in the authorized output columns.</summary>
    public int? GroupColumn { get; init; }

    /// <summary>Explicit detail matrix ID, or null for an ordinary detail projection.</summary>
    public string? MatrixId { get; init; }

    /// <summary>Expands matrix column paths into separate measure columns.</summary>
    public bool Rectangular { get; init; }

    /// <summary>Checks the declaration independently of any execution-time grants.</summary>
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(DataSetName);
        if (Columns.Count == 0) throw new ArgumentException("Select at least one analysis column.");
        if (GroupColumn is int key && (key < 0 || key >= Columns.Count))
        {
            throw new ArgumentOutOfRangeException(nameof(GroupColumn));
        }
        if (Rectangular && MatrixId is null) throw new ArgumentException("Rectangular analysis requires a matrix.");
        foreach (var column in Columns)
        {
            ArgumentNullException.ThrowIfNull(column);
            ArgumentException.ThrowIfNullOrWhiteSpace(column.Title);
            ArgumentException.ThrowIfNullOrWhiteSpace(column.Expression);
            if (!Enum.IsDefined(column.Type)) throw new ArgumentException("Unsupported analysis column type.");
        }
    }
}
