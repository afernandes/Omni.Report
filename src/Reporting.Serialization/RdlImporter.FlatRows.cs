using System.Xml.Linq;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Serialization.Internal;
using Reporting.Styling;
using static Reporting.Serialization.Internal.RdlXml;

namespace Reporting.Serialization;

public sealed partial class RdlImporter
{
    // A detail group can contain several static leaves. Only a single contiguous group following
    // static headers represents this model; a trailing footer must never become a repeating detail.
    private static bool TryReadFlatBlocks(XElement table, int rowCount, out int headerRows, out int detailRows)
    {
        var hierarchy = El(table, "TablixRowHierarchy");
        var leaves = hierarchy?.Descendants().Where(e => e.Name.LocalName == "TablixMember" &&
            El(e, "TablixMembers") is null).ToArray() ?? [];
        var groups = leaves.Select(leaf => leaf.AncestorsAndSelf().Where(e => e.Name.LocalName == "TablixMember")
            .Select(m => El(m, "Group")).FirstOrDefault(g => g is not null)).ToArray();
        headerRows = groups.TakeWhile(group => group is null).Count();
        detailRows = rowCount - headerRows;
        var detailGroup = groups.ElementAtOrDefault(headerRows);
        return detailGroup is not null && leaves.Length == rowCount && detailRows > 0 &&
            (rowCount > 2 || detailRows > 1 || Val(table, "RepeatColumnHeaders") is not null &&
                (headerRows == 0 || leaves.Take(headerRows).Any(m => Val(m, "RepeatOnNewPage") is not null))) &&
            groups.Skip(headerRows).All(g => g == detailGroup);
    }

    private static EquatableArray<double> ReadRowHeights(List<XElement> rows)
    {
        var values = rows.Select(row =>
        {
            string? raw = Val(row, "Height");
            if (raw?.EndsWith("mm", StringComparison.OrdinalIgnoreCase) == true &&
                double.TryParse(raw[..^2], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var mm) && mm is >= 0.1 and <= 10000)
            {
                return mm;
            }
            return ParseSize(raw)?.ToMm() ?? FlatTablixTemplate.DefaultHeightMm;
        }).ToArray();
        return values.All(h => h == FlatTablixTemplate.DefaultHeightMm) ? default : new(values);
    }

    private TablixElement ReadCompoundTable(XElement table, Rectangle bounds, List<XElement> rows,
        List<double> widths, int headerRows, int detailRows)
    {
        var cells = new List<TablixCell>();
        var coveredUntil = new int[widths.Count];
        for (int row = 0; row < rows.Count; row++)
        {
            var items = RowCells(rows[row]).ToList();
            bool physicalColumns = items.Count == widths.Count;
            int col = 0;
            foreach (var item in items)
            {
                if (!physicalColumns)
                {
                    while (col < coveredUntil.Length && coveredUntil[col] > row)
                    {
                        col++;
                    }
                }
                var contents = El(item, "CellContents");
                int across = ColSpanOf(item);
                int down = RowSpanOf(item);
                if (col < coveredUntil.Length && coveredUntil[col] <= row && (contents is not null || down > 1 || across > 1))
                {
                    var box = FirstTextbox(item);
                    string value = TextboxValue(box) ?? string.Empty;
                    var style = box is null ? Style.Default : ReadStyle(box) ?? Style.Default;
                    ReportElement? content = box is null ? null : RdlExpression.IsExpression(value)
                        ? new TextBoxElement { Expression = RdlExpression.Convert(value), Style = style }
                        : new LabelElement { Text = value, Style = style };
                    cells.Add(new(row, col, content, across, down));
                    Array.Fill(coveredUntil, (int)Math.Min(int.MaxValue, (long)row + down), col, Math.Min(across, widths.Count - col));
                }
                col += physicalColumns ? 1 : across;
            }
        }
        string? repeat = Val(table, "RepeatColumnHeaders") ??
            El(table, "TablixRowHierarchy")?.Descendants().FirstOrDefault(e => e.Name.LocalName == "RepeatOnNewPage")?.Value;
        return new TablixElement
        {
            Bounds = bounds,
            HeaderRowCount = headerRows,
            DetailRowCount = detailRows,
            DataSetName = Val(table, "DataSetName"),
            RowHeights = ReadRowHeights(rows),
            ColumnWidths = new EquatableArray<double>(widths),
            Cells = new EquatableArray<TablixCell>(cells),
            RepeatColumnHeaders = !string.Equals(repeat, "false", StringComparison.OrdinalIgnoreCase),
            KeepTogether = string.Equals(Val(table, "KeepTogether"), "true", StringComparison.OrdinalIgnoreCase),
            NoRowsMessage = RdlExpression.IsExpression(Val(table, "NoRowsMessage"))
                ? "=" + NoRowsOf(table) : NoRowsOf(table),
        };
    }
}
