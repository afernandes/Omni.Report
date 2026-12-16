using System.Xml.Linq;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using static System.Globalization.CultureInfo;

namespace Reporting.Serialization.Internal;

internal static class RepxTablixReader
{
    internal static TablixElement Read(
        XElement el,
        Rectangle bounds,
        Func<XElement, ReportElement> readElement)
    {
        var rowGroups = el.Element("RowGroups")?.Elements("Group").Select(ReadGroup).ToArray()
                         ?? Array.Empty<TablixGroup>();
        var colGroups = el.Element("ColumnGroups")?.Elements("Group").Select(ReadGroup).ToArray()
                         ?? Array.Empty<TablixGroup>();
        var cells = el.Element("Cells")?.Elements("Cell").Select(c =>
        {
            var content = c.Element("Content")?.Elements().FirstOrDefault();
            return new TablixCell(
                int.Parse((string?)c.Attribute("RowIndex") ?? "0", InvariantCulture),
                int.Parse((string?)c.Attribute("ColumnIndex") ?? "0", InvariantCulture),
                content is null ? null : readElement(content),
                ColumnSpan: int.TryParse((string?)c.Attribute("ColumnSpan"), System.Globalization.NumberStyles.Integer, InvariantCulture, out var cs) ? cs : 1,
                RowSpan: int.TryParse((string?)c.Attribute("RowSpan"), System.Globalization.NumberStyles.Integer, InvariantCulture, out var rs) ? rs : 1)
            {
                MeasureTitle = (string?)c.Attribute("MeasureTitle") ?? (string?)c.Attribute("TituloMedida"),
            };
        }).ToArray() ?? Array.Empty<TablixCell>();
        var rowHeights = el.Element("RowHeights")?.Elements("H")
            .Select(wt => double.TryParse(wt.Value, System.Globalization.NumberStyles.Any, InvariantCulture, out var d) ? d : 0d)
            .ToArray() ?? Array.Empty<double>();
        var columnWidths = el.Element("ColumnWidths")?.Elements("W")
            .Select(wt => double.TryParse(wt.Value, System.Globalization.NumberStyles.Any, InvariantCulture, out var d) ? d : 0d)
            .ToArray() ?? Array.Empty<double>();
        return new TablixElement
        {
            Bounds = bounds,
            DataSetName = el.Element("DataSetName")?.Value,
            MasterRelation = el.Element("MasterRelation")?.Value,
            RowGroups = new EquatableArray<TablixGroup>(rowGroups),
            ColumnGroups = new EquatableArray<TablixGroup>(colGroups),
            Cells = new EquatableArray<TablixCell>(cells),
            HeaderRowCount = (int?)el.Element("HeaderRowCount") ?? 1,
            DetailRowCount = (int?)el.Element("DetailRowCount") ?? 1,
            RowHeights = new EquatableArray<double>(rowHeights),
            ColumnWidths = new EquatableArray<double>(columnWidths),
            RowSubtotals = string.Equals(el.Element("RowSubtotals")?.Value, "true", StringComparison.OrdinalIgnoreCase),
            ColumnSubtotals = string.Equals(el.Element("ColumnSubtotals")?.Value, "true", StringComparison.OrdinalIgnoreCase),
            SubtotalLabel = el.Element("SubtotalLabel")?.Value,
            GrandTotalLabel = el.Element("GrandTotalLabel")?.Value,
            NoRowsMessage = el.Element("NoRowsMessage")?.Value,
            RepeatColumnHeaders = !string.Equals(el.Element("RepeatColumnHeaders")?.Value, "false", StringComparison.OrdinalIgnoreCase),
            KeepTogether = string.Equals(el.Element("KeepTogether")?.Value, "true", StringComparison.OrdinalIgnoreCase),
            MinColumnWidth = el.Element("MinColumnWidth") is { } mcw ? Formats.ParseUnit(mcw.Value) : Unit.Zero,
        };
    }

    private static TablixGroup ReadGroup(XElement g) => new(
        Name: (string?)g.Attribute("Name") ?? "",
        GroupExpression: (string?)g.Attribute("GroupExpression"),
        SortExpression: (string?)g.Attribute("SortExpression"),
        SortDescending: bool.Parse((string?)g.Attribute("SortDescending") ?? "false"));
}
