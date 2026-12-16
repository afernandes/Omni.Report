using System.Text.Json.Nodes;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using static Reporting.Serialization.Internal.RepJsonArrays;

namespace Reporting.Serialization.Internal;

internal static class RepJsonTablixReader
{
    internal static TablixElement Read(
        JsonObject o,
        Rectangle bounds,
        Func<JsonObject, ReportElement> readElement)
    {
        var rowGroups = ReadArray(o, "rowGroups", n => ReadGroup(n.AsObject()));
        var colGroups = ReadArray(o, "columnGroups", n => ReadGroup(n.AsObject()));
        var cells = ReadArray(o, "cells", n =>
        {
            var co = n.AsObject();
            ReportElement? content = co["content"] is JsonObject ce ? readElement(ce) : null;
            return new TablixCell((int?)co["rowIndex"] ?? 0, (int?)co["columnIndex"] ?? 0, content,
                ColumnSpan: (int?)co["columnSpan"] ?? 1, RowSpan: (int?)co["rowSpan"] ?? 1)
            {
                MeasureTitle = (string?)co["measureTitle"] ?? (string?)co["tituloMedida"],
            };
        });
        var rowHeights = ReadArray(o, "rowHeights", n => (double?)n ?? 0d);
        var columnWidths = ReadArray(o, "columnWidths", n => (double?)n ?? 0d);
        return new TablixElement
        {
            Bounds = bounds,
            DataSetName = (string?)o["dataSetName"],
            MasterRelation = (string?)o["masterRelation"],
            RowGroups = new EquatableArray<TablixGroup>(rowGroups),
            ColumnGroups = new EquatableArray<TablixGroup>(colGroups),
            Cells = new EquatableArray<TablixCell>(cells),
            HeaderRowCount = (int?)o["headerRowCount"] ?? 1,
            DetailRowCount = (int?)o["detailRowCount"] ?? 1,
            RowHeights = new EquatableArray<double>(rowHeights),
            ColumnWidths = new EquatableArray<double>(columnWidths),
            RowSubtotals = (bool?)o["rowSubtotals"] ?? false,
            ColumnSubtotals = (bool?)o["columnSubtotals"] ?? false,
            SubtotalLabel = (string?)o["subtotalLabel"],
            GrandTotalLabel = (string?)o["grandTotalLabel"],
            NoRowsMessage = (string?)o["noRowsMessage"],
            RepeatColumnHeaders = (bool?)o["repeatColumnHeaders"] ?? true,
            KeepTogether = (bool?)o["keepTogether"] ?? false,
            MinColumnWidth = o["minColumnWidth"] is { } mcw ? Formats.ParseUnit((string?)mcw) : Unit.Zero,
        };
    }

    private static TablixGroup ReadGroup(JsonObject o)
        => new((string?)o["name"] ?? "",
               (string?)o["groupExpression"],
               (string?)o["sortExpression"],
               (bool?)o["sortDescending"] ?? false);
}
