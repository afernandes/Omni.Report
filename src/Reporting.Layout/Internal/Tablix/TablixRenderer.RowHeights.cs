using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal static partial class TablixRenderer
{
    internal static bool CanGrow(TablixElement table) =>
        table.Cells.Any(c => c.Content is TextBoxElement { CanGrow: true });

    internal static bool UsesTemplate(TablixElement table) =>
        table.HasCustomFlatRows || table.RowHeights.Count > 0 || table.Cells.Any(c =>
            c.Content is TextBoxElement box && (box.CanGrow || TextElementRenderer.IsFormatted(box)) ||
            c.Content is { } content && (content.Style != Style.Default ||
                content.PropertyExpressions.Count > 0 || content.ConditionalFormats.Count > 0));

    internal static Unit MeasureTemplate(TablixElement table, Rectangle bounds,
        IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> records, ExpressionEvaluator evaluator,
        TemplateRenderer templates, IReportExpressionContext context,
        IReadOnlyDictionary<string, Style>? namedStyles, ITextMeasurer measurer, TextElementRenderer formatted)
    {
        var grid = new FlatTablixTemplate(table);
        if (grid.Columns == 0) return Unit.Zero;
        var edges = ComputeColumnEdges(table.ColumnWidths, grid.Columns, bounds.X.ToMm(), bounds.Width.ToMm());
        var heights = BaseHeights(table, grid);
        var growing = GrowingCells(grid);
        GrowRows(heights, growing, true, grid.HeaderRows, edges, evaluator, templates, context, namedStyles, measurer, table.Id, -1, formatted);
        double total = heights.Take(grid.HeaderRows).Sum();
        if (!growing.Any(c => c.RowIndex >= grid.HeaderRows))
        {
            return Unit.FromMm(total + records.Count * heights.Skip(grid.HeaderRows).Sum());
        }
        for (int index = 0; index < records.Count; index++)
        {
            var current = (double[])heights.Clone();
            GrowRows(current, growing, false, grid.HeaderRows, edges, evaluator, templates,
                new RowScopedContext(context, records[index]), namedStyles, measurer, table.Id, index, formatted);
            total += current.Skip(grid.HeaderRows).Sum();
        }
        return Unit.FromMm(total);
    }

    private static double[] BaseHeights(TablixElement table, FlatTablixTemplate grid)
    {
        if ((long)grid.HeaderRows + grid.DetailRows > FlatTablixEditor.MaximumAxisLength)
        {
            throw new InvalidOperationException("The table exceeds the supported template row count.");
        }
        return Enumerable.Range(0, grid.PhysicalRows(1)).Select(i => FlatTablixTemplate.HeightMm(table, i)).ToArray();
    }

    // Grow single rows first. A span needs only the remaining deficit, added to its last row.
    private static TablixCell[] GrowingCells(FlatTablixTemplate grid) => grid.Cells
        .Where(c => c.Content is TextBoxElement { CanGrow: true }).OrderBy(c => c.RowSpan).ToArray();

    private static void GrowRows(double[] heights, TablixCell[] cells, bool header, int headerRows,
        double[] edges, ExpressionEvaluator evaluator, TemplateRenderer templates,
        IReportExpressionContext context, IReadOnlyDictionary<string, Style>? namedStyles, ITextMeasurer? measurer,
        string tableId, int record, TextElementRenderer? formatted)
    {
        if (measurer is null) return;
        foreach (var cell in cells)
        {
            if ((cell.RowIndex < headerRows) != header) continue;
            var content = PropertyPathBinder.Evaluate(cell.Content!, evaluator, context, measuring: true);
            var style = StyleResolver.Resolve(content, evaluator, context, namedStyles);
            double width = edges[cell.ColumnIndex + cell.ColumnSpan] - edges[cell.ColumnIndex]
                - (style.Padding?.Horizontal.ToMm() ?? 2 * PadMm);
            if (width <= 0) continue;
            var textStyle = new TextStyle(style.Font ?? new Font("Arial", 8.5, header ? FontStyle.Bold : FontStyle.Regular),
                style.ForeColor ?? (header ? HeaderText : BodyText), style.HorizontalAlignment,
                style.VerticalAlignment, style.WordWrap);
            double measured;
            if (content is TextBoxElement box && TextElementRenderer.IsFormatted(box))
            {
                double fullWidth = edges[cell.ColumnIndex + cell.ColumnSpan] - edges[cell.ColumnIndex];
                var target = StyledText("", Rect(0, 0, fullWidth, 0), header, tableId, style);
                formatted ??= new TextElementRenderer(evaluator, templates, measurer);
                measured = formatted.ComposeCell(tableId, cell, record, box, target, context, style.Format,
                    measuring: true).Bounds.Height.ToMm();
            }
            else
            {
                string text = ResolvedText.From(content, evaluator, templates, context, style.Format).Text;
                measured = measurer.Measure(text, textStyle, Unit.FromMm(width)).Height.ToMm();
            }
            double required = measured + (style.Padding?.Vertical.ToMm() ?? 0);
            int last = cell.RowIndex + cell.RowSpan - 1;
            for (int i = cell.RowIndex; i < last; i++) required -= heights[i];
            heights[last] = Math.Max(heights[last], required);
        }
    }
}
