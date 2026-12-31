using System.Text.Json.Nodes;
using System.Xml.Linq;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Serialization.Internal;

internal static partial class RdlWriter
{
    internal const string MatrixTotalMember = "OmniMatrixTotal";

    private static XElement WriteMeasureMatrix(TablixElement matrix, IReadOnlyList<TablixCell> measures, List<string> warnings)
    {
        bool titles = measures.Count > 1 || measures[0].MeasureTitle is not null;
        var columns = Axis(true);
        var rows = Axis(false);
        int columnCount = LeafCount(columns);
        int rowCount = LeafCount(rows);
        var width = Unit.FromMm(Math.Max(1, matrix.Bounds.Width.ToMm() / columnCount));
        var bodyColumns = new XElement(Rdl + "TablixColumns", Enumerable.Range(0, columnCount)
            .Select(_ => new XElement(Rdl + "TablixColumn", new XElement(Rdl + "Width", Size(width)))));
        var bodyRows = new XElement(Rdl + "TablixRows");
        for (int row = 0; row < rowCount; row++)
        {
            var cells = new XElement(Rdl + "TablixCells");
            for (int col = 0; col < columnCount; col++)
            {
                bool detail = row == 0 && col < measures.Count;
                cells.Add(new XElement(Rdl + "TablixCell", BodyCell(measures[col % measures.Count], detail, matrix.DataSetName, warnings)));
            }
            bodyRows.Add(new XElement(Rdl + "TablixRow", new XElement(Rdl + "Height", "6.5mm"), cells));
        }
        var body = new XElement(Rdl + "TablixBody", bodyColumns, bodyRows);
        var tablix = new XElement(Rdl + "Tablix", body, columns, rows);
        if (FindCell(matrix, 0, 0)?.Content is { } corner)
        {
            int headerRows = matrix.ColumnGroups.Count + (titles ? 1 : 0);
            var contents = CellContents(corner, warnings);
            if (headerRows > 1) contents.Add(new XElement(Rdl + "RowSpan", headerRows));
            if (matrix.RowGroups.Count > 1) contents.Add(new XElement(Rdl + "ColSpan", matrix.RowGroups.Count));
            tablix.Add(new XElement(Rdl + "TablixCorner", new XElement(Rdl + "TablixCornerRows",
                new XElement(Rdl + "TablixCornerRow", new XElement(Rdl + "TablixCornerCell", contents)),
                Enumerable.Range(1, headerRows - 1).Select(_ => new XElement(Rdl + "TablixCornerRow")))));
        }
        tablix.Add(new XElement(Rdl + "RepeatColumnHeaders", matrix.RepeatColumnHeaders),
            new XElement(Rdl + "RepeatRowHeaders", true));
        if (matrix.KeepTogether) tablix.Add(new XElement(Rdl + "KeepTogether", true));
        if (matrix.DataSetName is not null) tablix.Add(new XElement(Rdl + "DataSetName", matrix.DataSetName));
        if (matrix.NoRowsMessage is not null) tablix.Add(new XElement(Rdl + "NoRowsMessage", matrix.NoRowsMessage));
        return tablix;

        XElement Axis(bool horizontal)
        {
            var groups = horizontal ? matrix.ColumnGroups : matrix.RowGroups;
            bool totals = horizontal ? matrix.ColumnSubtotals : matrix.RowSubtotals;
            var axis = WriteTablixHierarchy(horizontal ? "TablixColumnHierarchy" : "TablixRowHierarchy", groups, false, warnings);
            var levels = axis.Descendants(Rdl + "TablixMember").ToArray();
            for (int i = 0; i < levels.Length; i++)
            {
                var member = levels[i];
                int size = horizontal ? 7 : 22;
                member.Add(Header(size, ValueOf(groups[i].GroupExpression)));
                if (horizontal && titles && i == levels.Length - 1) member.Add(MeasureMembers());
                if (!totals) continue;

                string totalLabel = i == 0 ? matrix.GrandTotalLabel ?? "Total geral"
                    : SubtotalExpression(matrix.SubtotalLabel ?? "Total {0}", groups[i - 1].GroupExpression!);
                var total = new XElement(Rdl + "TablixMember",
                    new XElement(Rdl + "DataElementName", MatrixTotalMember),
                    Header(size * (levels.Length - i), totalLabel));
                if (horizontal && titles) total.Add(MeasureMembers());
                member.AddAfterSelf(total);
            }
            return axis;
        }

        XElement MeasureMembers() => new(Rdl + "TablixMembers", measures.Select((cell, i) =>
            new XElement(Rdl + "TablixMember", Header(7, cell.MeasureTitle ?? cell.Content?.Name ?? $"Measure {i + 1}"))));
    }

    private static int LeafCount(XElement hierarchy) => hierarchy.Descendants(Rdl + "TablixMember")
        .Count(member => member.Element(Rdl + "TablixMembers") is null);

    private static XElement Header(int sizeMm, string value) => new(Rdl + "TablixHeader",
        new XElement(Rdl + "Size", Size(Unit.FromMm(sizeMm))), CellContents(new LabelElement { Text = value }, []));

    private static string SubtotalExpression(string format, string expression)
    {
        if (!format.Contains("{0}", StringComparison.Ordinal)) return format;
        var field = ValueOf(expression).TrimStart('=');
        return "=" + string.Join(" & CStr(" + field + ") & ", format.Split("{0}")
            .Select(part => "\"" + part.Replace("\"", "\"\"") + "\""));
    }

    private static XElement BodyCell(TablixCell cell, bool detail, string? dataset, List<string> warnings)
    {
        var text = (TextBoxElement)cell.Content!;
        // A legacy field cell has implicit Sum semantics. In a grouped RDL textbox a bare field means First.
        var expression = RdlMatrixExpression.Project(text.Expression, dataset);
        if (text.Paragraphs.Count > 0 || text.TextRuns.Count > 0)
        {
            warnings.Add($"Matrix measure '{text.Id}': RDL preserves the aggregate but drops its formatted display template.");
        }
        var contents = CellContents(text with { Expression = expression, Paragraphs = default, TextRuns = default }, warnings);
        var textbox = contents.Element(Rdl + "Textbox")!;
        if (!detail)
        {
            textbox.SetAttributeValue("Name", SyntheticNamePrefix + Guid.NewGuid().ToString("n"));
            return contents;
        }
        var properties = new XElement(Rdl + "CustomProperties");
        Add("omni:MeasureId", text.Id);
        if (expression != text.Expression) Add("omni:MeasureExpression", text.Expression);
        if (cell.MeasureTitle is null) Add("omni:ImplicitMeasureTitle", "true");
        if (text.ConditionalFormats.Count > 0)
        {
            var rules = new JsonArray(text.ConditionalFormats.Select(RepJsonWriter.WriteConditionalFormat).ToArray());
            Add("omni:ConditionalFormats", rules.ToJsonString());
        }
        textbox.Add(properties);
        return contents;

        void Add(string name, string value) => properties.Add(new XElement(Rdl + "CustomProperty",
            new XElement(Rdl + "Name", name), new XElement(Rdl + "Value", value)));
    }
}
