using System.Xml.Linq;
using Reporting.Elements;
using Reporting.Geometry;
using static System.Globalization.CultureInfo;

namespace Reporting.Serialization.Internal;

internal static class RepxTablixWriter
{
    internal static XElement[] Write(TablixElement t, Func<ReportElement, XElement> writeElement)
    {
        var content = new List<XElement>();
        if (t.DataSetName is not null) content.Add(new XElement("DataSetName", t.DataSetName));
        if (t.MasterRelation is not null) content.Add(new XElement("MasterRelation", t.MasterRelation));
        if (t.RowSubtotals) content.Add(new XElement("RowSubtotals", "true"));
        if (t.ColumnSubtotals) content.Add(new XElement("ColumnSubtotals", "true"));
        if (t.SubtotalLabel is not null) content.Add(new XElement("SubtotalLabel", t.SubtotalLabel));
        if (t.GrandTotalLabel is not null) content.Add(new XElement("GrandTotalLabel", t.GrandTotalLabel));
        if (t.NoRowsMessage is not null) content.Add(new XElement("NoRowsMessage", t.NoRowsMessage));
        if (!t.RepeatColumnHeaders) content.Add(new XElement("RepeatColumnHeaders", "false")); // default true
        if (t.KeepTogether) content.Add(new XElement("KeepTogether", "true")); // default false
        if (t.MinColumnWidth > Unit.Zero) content.Add(new XElement("MinColumnWidth", Formats.FormatUnit(t.MinColumnWidth))); // default 0 (no column tiling)
        if (t.HeaderRowCount != 1) content.Add(new XElement("HeaderRowCount", t.HeaderRowCount));
        if (t.DetailRowCount != 1) content.Add(new XElement("DetailRowCount", t.DetailRowCount));
        if (t.RowHeights.Count > 0)
        {
            content.Add(new XElement("RowHeights",
                t.RowHeights.Select(wt => new XElement("H", wt.ToString(InvariantCulture)))));
        }
        if (t.ColumnWidths.Count > 0)
        {
            content.Add(new XElement("ColumnWidths",
                t.ColumnWidths.Select(wt => new XElement("W", wt.ToString(InvariantCulture)))));
        }
        if (t.RowGroups.Count > 0)
        {
            content.Add(new XElement("RowGroups", t.RowGroups.Select(WriteGroup)));
        }
        if (t.ColumnGroups.Count > 0)
        {
            content.Add(new XElement("ColumnGroups", t.ColumnGroups.Select(WriteGroup)));
        }
        if (t.Cells.Count > 0)
        {
            content.Add(new XElement("Cells", t.Cells.Select(c => WriteCell(c, writeElement))));
        }
        return [.. content];
    }

    private static XElement WriteCell(TablixCell c, Func<ReportElement, XElement> writeElement)
    {
        var ce = new XElement("Cell",
            new XAttribute("RowIndex", c.RowIndex.ToString(InvariantCulture)),
            new XAttribute("ColumnIndex", c.ColumnIndex.ToString(InvariantCulture)));
        if (c.MeasureTitle is not null)
        {
            ce.Add(new XAttribute("MeasureTitle", c.MeasureTitle));
        }
        if (c.ColumnSpan != 1)
        {
            ce.Add(new XAttribute("ColumnSpan", c.ColumnSpan.ToString(InvariantCulture)));
        }
        if (c.RowSpan != 1)
        {
            ce.Add(new XAttribute("RowSpan", c.RowSpan.ToString(InvariantCulture)));
        }
        if (c.Content is not null)
        {
            ce.Add(new XElement("Content", writeElement(c.Content)));
        }
        return ce;
    }

    private static XElement WriteGroup(TablixGroup g)
    {
        var ge = new XElement("Group", new XAttribute("Name", g.Name));
        if (g.GroupExpression is not null) ge.SetAttributeValue("GroupExpression", g.GroupExpression);
        if (g.SortExpression is not null)  ge.SetAttributeValue("SortExpression", g.SortExpression);
        if (g.SortDescending)              ge.SetAttributeValue("SortDescending", true);
        return ge;
    }
}
