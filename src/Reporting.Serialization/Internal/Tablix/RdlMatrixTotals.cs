using System.Xml.Linq;
using static Reporting.Serialization.Internal.RdlXml;

namespace Reporting.Serialization.Internal;

internal static class RdlMatrixTotals
{
    internal static (bool RowTotals, bool ColumnTotals) Infer(RdlMatrixAxis rowAxis, RdlMatrixAxis columnAxis,
        List<List<XElement>> rows, List<XElement> firstRow, Action<string> warn)
    {
        var rowLeaves = rowAxis.Leaves;
        var colLeaves = columnAxis.Leaves;
        var detailCols = columnAxis.Details;
        bool rowTotals = rowAxis.HasTotals;
        bool colTotals = columnAxis.HasTotals;

        // A static sibling outside the dynamic path can be a total. Verify its values by ordinal against
        // the detail template; two identical expressions INSIDE the dynamic path are independent measures.
        for (int i = 0; i < rows.Count && i < rowLeaves.Length; i++)
        {
            if (rowLeaves[i].Detail) continue;
            if (rows[i].Select(Raw).SequenceEqual(firstRow.Select(Raw)) && rowLeaves[i].Branch is not null)
                rowTotals = true;
            else if (!rowLeaves[i].Total)
                warn($"static row {i + 1} cannot be represented as a measure row");
            else if (!rows[i].Select(Raw).SequenceEqual(firstRow.Select(Raw)))
                warn($"row total {i + 1} uses custom expressions; totals are recalculated");
        }
        // Only a complete block of repeated measures can be inferred as a total in an unmarked RDL.
        // A static column repeating just one measure of a pair does not imply a second total column.
        var staticBlocks = colLeaves.Select((leaf, index) => (leaf, index))
            .Where(entry => !entry.leaf.Detail && entry.index < firstRow.Count)
            .GroupBy(entry => entry.leaf.Branch);
        foreach (var block in staticBlocks)
        {
            var entries = block.ToArray();
            bool matches = entries.Length == detailCols.Length && entries.Select(e => Raw(firstRow[e.index]))
                .SequenceEqual(detailCols.Select(i => i < firstRow.Count ? Raw(firstRow[i]) : null));
            if (entries.All(entry => entry.leaf.Total))
            {
                if (!matches) warn($"column total at {entries[0].index + 1} uses custom expressions; totals are recalculated");
            }
            else if (matches && block.Key is not null)
            {
                colTotals = true;
            }
            else
            {
                warn($"static column {entries[0].index + 1} cannot be represented as a measure");
            }
        }
        return (rowTotals, colTotals);

        static string? Raw(XElement cell) => TextboxValue(FirstTextbox(cell));
    }
}
