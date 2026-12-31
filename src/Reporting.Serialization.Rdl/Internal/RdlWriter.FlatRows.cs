using System.Xml.Linq;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Serialization.Internal;

internal static partial class RdlWriter
{
    private static XElement WriteCompoundTable(TablixElement table, List<string> warnings)
    {
        var template = new FlatTablixTemplate(table);
        if (template.HasInvalidRows || template.HasInvalidSpans)
        {
            warnings.Add($"Flat table '{table.Name ?? table.Id}' contains invalid cells outside its template or overlapping another cell.");
        }
        int columnCount = Math.Max(1, template.Columns);
        var weights = Enumerable.Range(0, columnCount)
            .Select(i => i < table.ColumnWidths.Count ? Math.Max(0, table.ColumnWidths[i]) : 0).ToArray();
        double average = weights.Average();
        var widths = weights.Select(w => w > 0 ? w : average > 0 ? average : 1).ToArray();
        double total = widths.Sum();
        var columns = widths.Select(w => new XElement(Rdl + "TablixColumn",
            new XElement(Rdl + "Width", Size(Unit.FromMm(table.Bounds.Width.ToMm() * w / total)))));
        var rows = new XElement(Rdl + "TablixRows");
        var anchors = template.Cells.ToDictionary(c => (c.RowIndex, c.ColumnIndex));
        for (int row = 0; row < template.PhysicalRows(1); row++)
        {
            var cells = new XElement(Rdl + "TablixCells");
            for (int col = 0; col < columnCount; col++)
            {
                var item = new XElement(Rdl + "TablixCell");
                if (anchors.TryGetValue((row, col), out var cell))
                {
                    var contents = cell.Content is null ? new XElement(Rdl + "CellContents") : CellContents(cell.Content, warnings);
                    if (cell.ColumnSpan > 1)
                    {
                        contents.Add(new XElement(Rdl + "ColSpan", cell.ColumnSpan));
                    }
                    if (cell.RowSpan > 1)
                    {
                        contents.Add(new XElement(Rdl + "RowSpan", cell.RowSpan));
                    }
                    item.Add(contents);
                }
                cells.Add(item);
            }
            rows.Add(new XElement(Rdl + "TablixRow", new XElement(Rdl + "Height", FormattableString.Invariant($"{FlatTablixTemplate.HeightMm(table, row)}mm")), cells));
        }
        var rowMembers = new XElement(Rdl + "TablixMembers");
        for (int i = 0; i < template.HeaderRows; i++)
        {
            rowMembers.Add(new XElement(Rdl + "TablixMember", new XElement(Rdl + "KeepWithGroup", "After"),
                new XElement(Rdl + "RepeatOnNewPage", table.RepeatColumnHeaders)));
        }
        var detail = new XElement(Rdl + "TablixMember", new XElement(Rdl + "Group", new XAttribute("Name", "Details_" + table.Id)));
        if (template.DetailRows > 1)
        {
            detail.Add(StaticMembers(template.DetailRows));
        }
        rowMembers.Add(detail);
        var tablix = new XElement(Rdl + "Tablix",
            new XElement(Rdl + "TablixBody", new XElement(Rdl + "TablixColumns", columns), rows),
            new XElement(Rdl + "TablixColumnHierarchy", StaticMembers(columnCount)),
            new XElement(Rdl + "TablixRowHierarchy", rowMembers),
            new XElement(Rdl + "RepeatColumnHeaders", table.RepeatColumnHeaders));
        if (table.KeepTogether)
        {
            tablix.Add(new XElement(Rdl + "KeepTogether", true));
        }
        if (table.DataSetName is not null)
        {
            tablix.Add(new XElement(Rdl + "DataSetName", table.DataSetName));
        }
        if (table.NoRowsMessage is not null)
        {
            tablix.Add(new XElement(Rdl + "NoRowsMessage", table.NoRowsMessage.StartsWith('=')
                ? ValueOf(table.NoRowsMessage[1..]) : table.NoRowsMessage));
        }
        return tablix;
    }

    private static XElement StaticMembers(int count) => new(Rdl + "TablixMembers",
        Enumerable.Range(0, count).Select(_ => new XElement(Rdl + "TablixMember")));
}
