using System.Text.Json.Nodes;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Serialization.Internal;

internal static class RepJsonTablixWriter
{
    internal static void Write(
        JsonObject o,
        TablixElement tablix,
        Func<ReportElement, JsonObject> writeElement)
    {
        if (tablix.DataSetName is not null)
        {
            o["dataSetName"] = tablix.DataSetName;
        }
        if (tablix.MasterRelation is not null)
        {
            o["masterRelation"] = tablix.MasterRelation;
        }
        if (tablix.RowSubtotals)
        {
            o["rowSubtotals"] = true;
        }
        if (tablix.ColumnSubtotals)
        {
            o["columnSubtotals"] = true;
        }
        if (tablix.SubtotalLabel is not null)
        {
            o["subtotalLabel"] = tablix.SubtotalLabel;
        }
        if (tablix.GrandTotalLabel is not null)
        {
            o["grandTotalLabel"] = tablix.GrandTotalLabel;
        }
        if (tablix.NoRowsMessage is not null)
        {
            o["noRowsMessage"] = tablix.NoRowsMessage;
        }
        if (!tablix.RepeatColumnHeaders)
        {
            o["repeatColumnHeaders"] = false; // default true
        }
        if (tablix.KeepTogether)
        {
            o["keepTogether"] = true; // default false
        }
        if (tablix.MinColumnWidth > Unit.Zero)
        {
            o["minColumnWidth"] = Formats.FormatUnit(tablix.MinColumnWidth); // default 0 (no column tiling)
        }
        if (tablix.HeaderRowCount != 1)
        {
            o["headerRowCount"] = tablix.HeaderRowCount;
        }
        if (tablix.DetailRowCount != 1)
        {
            o["detailRowCount"] = tablix.DetailRowCount;
        }
        if (tablix.RowHeights.Count > 0)
        {
            o["rowHeights"] = new JsonArray(tablix.RowHeights.Select(wt => (JsonNode?)wt).ToArray());
        }
        if (tablix.ColumnWidths.Count > 0)
        {
            o["columnWidths"] = new JsonArray(tablix.ColumnWidths.Select(wt => (JsonNode?)wt).ToArray());
        }
        if (tablix.RowGroups.Count > 0)
        {
            o["rowGroups"] = new JsonArray(tablix.RowGroups.Select(g => (JsonNode?)WriteGroup(g)).ToArray());
        }
        if (tablix.ColumnGroups.Count > 0)
        {
            o["columnGroups"] = new JsonArray(tablix.ColumnGroups.Select(g => (JsonNode?)WriteGroup(g)).ToArray());
        }
        if (tablix.Cells.Count > 0)
        {
            o["cells"] = new JsonArray(tablix.Cells.Select(c => (JsonNode?)WriteCell(c, writeElement)).ToArray());
        }
    }

    private static JsonObject WriteCell(TablixCell c, Func<ReportElement, JsonObject> writeElement)
    {
        var co = new JsonObject { ["rowIndex"] = c.RowIndex, ["columnIndex"] = c.ColumnIndex };
        if (c.MeasureTitle is not null)
        {
            co["measureTitle"] = c.MeasureTitle;
        }
        if (c.ColumnSpan != 1)
        {
            co["columnSpan"] = c.ColumnSpan;
        }
        if (c.RowSpan != 1)
        {
            co["rowSpan"] = c.RowSpan;
        }
        if (c.Content is not null)
        {
            co["content"] = writeElement(c.Content);
        }
        return co;
    }

    private static JsonObject WriteGroup(TablixGroup g)
    {
        var o = new JsonObject { ["name"] = g.Name };
        if (g.GroupExpression is not null)
        {
            o["groupExpression"] = g.GroupExpression;
        }
        if (g.SortExpression is not null)
        {
            o["sortExpression"] = g.SortExpression;
        }
        if (g.SortDescending)
        {
            o["sortDescending"] = true;
        }
        return o;
    }
}
