using Reporting.Elements;

namespace Reporting.Serialization.Internal;

/// <summary>Chooses the RDL layout and reports projection losses before any cell is written.</summary>
internal readonly record struct RdlTablixProjection(
    RdlTablixKind Kind,
    IReadOnlyList<TablixCell> Measures)
{
    internal static RdlTablixProjection Analyze(TablixElement tx, ICollection<string> warnings)
    {
        if (!string.IsNullOrWhiteSpace(tx.MasterRelation))
        {
            warnings.Add($"RDL_MATRIX_RELATION: Matrix '{tx.Name ?? tx.Id}': RDL export cannot preserve the master relation '{tx.MasterRelation}'.");
        }
        if ((tx.HasCustomFlatRows || tx.RowHeights.Count > 0) && tx.RowGroups.Count == 0 && tx.ColumnGroups.Count == 0)
        {
            return new(RdlTablixKind.CompoundTable, []);
        }
        var measures = tx.GetMeasureCells();
        if (tx.RowGroups.Count > 0 && tx.ColumnGroups.Count > 0 && measures.Count > 0 &&
            tx.RowGroups.Concat(tx.ColumnGroups).All(g => !string.IsNullOrWhiteSpace(g.GroupExpression)))
        {
            if (tx.Cells.Any(c => !measures.Contains(c) && (c.RowIndex != 0 || c.ColumnIndex != 0))
                || measures.Any(c => c.RowSpan != 1 || c.ColumnSpan != 1 || c.RowIndex != 1))
            {
                warnings.Add($"Matrix '{tx.Name ?? tx.Id}' contains stacked, merged or non-measure cells outside the supported horizontal layout.");
            }
            return new(RdlTablixKind.MeasureMatrix, measures);
        }
        if (measures.Count > 1 || measures.Any(c => c.MeasureTitle is not null))
        {
            warnings.Add($"Tablix '{tx.Name ?? tx.Id}' needs dynamic groups on both axes to export all horizontal measures.");
        }
        return new(RdlTablixKind.SingleValue, []);
    }
}
