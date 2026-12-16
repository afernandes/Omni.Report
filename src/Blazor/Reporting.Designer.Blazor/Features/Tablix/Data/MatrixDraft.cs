using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Expressions;

namespace Reporting.Designer.Blazor.Features.Tablix.Data;

internal sealed class MatrixDraft
{
    private readonly ExpressionCompiler _compiler = new();
    public TablixElement Original { get; }
    public bool Converting => !Original.IsMatrix();
    public bool ConfirmReplacement { get; set; }
    public string Source { get; set; }
    public string Relation { get; set; }
    public List<TablixGroup> Rows { get; }
    public List<TablixGroup> Columns { get; }
    public List<MatrixValue> Values { get; }
    public bool RowTotals { get; set; }
    public bool ColumnTotals { get; set; }
    public string Subtotal { get; set; }
    public string GrandTotal { get; set; }
    public string EmptyMessage { get; set; }
    public string Corner { get; set; }

    public MatrixDraft(TablixElement table, string? defaultSource)
    {
        Original = table;
        Source = table.DataSetName ?? defaultSource ?? "";
        Relation = table.MasterRelation ?? "";
        Rows = Converting ? [] : table.RowGroups.ToList();
        Columns = Converting ? [] : table.ColumnGroups.ToList();
        Values = Converting ? [] : table.GetMeasureCells().Select(c => new MatrixValue(c)).ToList();
        RowTotals = table.RowSubtotals;
        ColumnTotals = table.ColumnSubtotals;
        Subtotal = table.SubtotalLabel ?? "";
        GrandTotal = table.GrandTotalLabel ?? "";
        EmptyMessage = table.NoRowsMessage ?? "";
        Corner = !Converting && CornerCell?.Content is LabelElement label ? label.Text : "";
    }

    private TablixCell? CornerCell => Original.Cells.FirstOrDefault(c => c.RowIndex == 0 && c.ColumnIndex == 0);

    public void AddGroup(bool row, string field)
    {
        var groups = row ? Rows : Columns;
        string prefix = row ? "Rows" : "Cols";
        int suffix = groups.Count;
        while (groups.Any(g => g.Name == prefix + suffix)) suffix++;
        groups.Add(new TablixGroup(prefix + suffix, field.Length == 0 ? "" : $"Fields.{field}"));
    }

    public void AddValue(string field, bool count)
    {
        string operand = field.Length == 0 ? "1" : $"Fields.{field}";
        string function = count || field.Length == 0 ? "Count" : "Sum";
        var text = new TextBoxElement { Expression = $"{function}({operand})" };
        Values.Add(new MatrixValue(new TablixCell(1, Values.Count + 1, text)
        {
            MeasureTitle = field.Length == 0 ? $"Measure {Values.Count + 1}" : field
        }));
    }

    public static void Move<T>(List<T> items, int index, int offset)
    {
        int next = index + offset;
        if ((uint)index >= items.Count || (uint)next >= items.Count) return;
        (items[index], items[next]) = (items[next], items[index]);
    }

    private bool Valid(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) return false;
        try { _compiler.Compile(expression); }
        catch (Exception error) when (error is ExpressionParseException or ArgumentException) { return false; }
        return true;
    }

    public string? Problem(IEnumerable<DesignerRelation> relations)
    {
        if (string.IsNullOrWhiteSpace(Source)) return "Select a data source.";
        if (Relation.Length > 0 && relations.Count(r => r.Name == Relation &&
            string.Equals(r.ChildSource, Source, StringComparison.OrdinalIgnoreCase)) != 1)
        {
            return "Select a valid master relation or choose all records.";
        }
        if (Rows.Count == 0 || Columns.Count == 0 || Values.Count == 0)
            return "Add at least one row group, column group and value.";
        if (Rows.Concat(Columns).Any(g => !Valid(g.GroupExpression) ||
            !string.IsNullOrWhiteSpace(g.SortExpression) && !Valid(g.SortExpression)))
        {
            return "Check the group and sort expressions.";
        }
        var evaluator = new ExpressionEvaluator(_compiler);
        if (Values.Any(v => !Valid(v.Operand) || !evaluator.ParseMeasureExpression(v.Formula).IsSupported))
        {
            return "Check the value expressions.";
        }
        return null;
    }

    public TablixElement Build()
    {
        List<TablixCell> cells = Converting ? [] : Original.Cells.Where(c => c.RowIndex == 0 || c.ColumnIndex == 0).ToList();
        int corner = cells.FindIndex(c => c.RowIndex == 0 && c.ColumnIndex == 0);
        if (corner < 0)
        {
            if (Converting || Corner.Length > 0) cells.Insert(0, new TablixCell(0, 0, new LabelElement { Text = Corner }));
        }
        else if (cells[corner].Content is LabelElement label)
        {
            cells[corner] = cells[corner] with { Content = label with { Text = Corner } };
        }
        cells.AddRange(Values.Select((v, i) => v.Build(i + 1)));
        return Original with
        {
            DataSetName = Source,
            MasterRelation = Optional(Relation),
            RowGroups = new(Rows),
            ColumnGroups = new(Columns),
            Cells = new(cells),
            RowSubtotals = RowTotals,
            ColumnSubtotals = ColumnTotals,
            SubtotalLabel = Optional(Subtotal),
            GrandTotalLabel = Optional(GrandTotal),
            NoRowsMessage = Optional(EmptyMessage),
            HeaderRowCount = Converting ? 1 : Original.HeaderRowCount,
            DetailRowCount = Converting ? 1 : Original.DetailRowCount,
            RowHeights = Converting ? default : Original.RowHeights,
            ColumnWidths = Converting ? default : Original.ColumnWidths
        };
    }

    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
