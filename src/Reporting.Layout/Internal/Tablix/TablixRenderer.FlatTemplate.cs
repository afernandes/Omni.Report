using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Layout.Tabular;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal static partial class TablixRenderer
{
    // The cursor counts physical rows of the original table. Reprinted headers consume page space only.
    private static List<LayoutPrimitive> RenderTemplateSlice(
        TablixElement table, Rectangle bounds, IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> records,
        ExpressionEvaluator evaluator, TemplateRenderer templates, IReportExpressionContext context,
        IReadOnlyDictionary<string, Style>? namedStyles, int start, double maxHeightMm,
        out int consumed, out int next, out Unit height, ITextMeasurer? measurer, TextElementRenderer? formatted, ExpressionTest? probe)
    {
        var result = new List<LayoutPrimitive>();
        int recordIndex = -1;
        var template = new FlatTablixTemplate(table);
        var heights = BaseHeights(table, template);
        int total = template.PhysicalRows(records.Count);
        int cursor = Math.Max(0, start);
        consumed = 0;
        next = -1;
        height = Unit.Zero;
        if (cursor >= total || template.Columns == 0 || bounds.Width.ToMm() <= 1)
        {
            return result;
        }

        double limit = start < 0 ? double.PositiveInfinity : maxHeightMm;
        var growing = GrowingCells(template);
        var edges = ComputeColumnEdges(table.ColumnWidths, template.Columns, bounds.X.ToMm(), bounds.Width.ToMm());
        var grid = new TablixEdgeWriter(result, edges, table.Id);
        double drawn = 0;
        GrowRows(heights, growing, true, template.HeaderRows, edges, evaluator, templates, context, namedStyles, measurer, table.Id, -1, formatted);

        // Keep every formatted anchor intact, including all rows it spans.
        var anchorsToKeep = template.Cells.Where(c => c.Content is TextBoxElement box &&
            TextElementRenderer.IsFormatted(box)).OrderByDescending(c => c.RowIndex).ToArray();

        // Coordinates are rounded to mils. Only clip a single oversized row on an empty page.
        int Fit(int first, int end, double[] sizes)
        {
            double used = drawn;
            int i = first;
            while (i < end && used + sizes[i] <= limit + 0.0127) used += sizes[i++];
            if (i == first && drawn == 0 && !anchorsToKeep.Any(c => c.RowIndex == first)) i++;
            foreach (var anchor in anchorsToKeep)
            {
                if (anchor.RowIndex >= first && anchor.RowIndex < i && anchor.RowIndex + anchor.RowSpan > i)
                    i = anchor.RowIndex;
            }
            return i - first;
        }

        // A fragment has its own closed border. On continuation, a clipped cell displays its anchor's
        // content again, resolved against the same record, with no internal grid lines through the merge.
        void DrawFragment(int first, int count, bool header, IReportExpressionContext rowContext, double[] sizes)
        {
            var lines = new double[count + 1];
            lines[0] = bounds.Y.ToMm() + drawn;
            for (int i = 0; i < count; i++)
            {
                lines[i + 1] = lines[i] + Math.Min(sizes[first + i], limit);
            }
            double blockHeight = lines[^1] - lines[0];
            if (header)
            {
                result.Add(Fill(edges[0], lines[0], bounds.Width.ToMm(), blockHeight, HeaderBg, table.Id));
            }
            var cells = template.Cells.Where(c => c.RowIndex < first + count &&
                (long)c.RowIndex + c.RowSpan > first).ToArray();
            var anchors = new Dictionary<TablixCell, int>(ReferenceEqualityComparer.Instance);
            foreach (var cell in cells)
            {
                int from = Math.Max(first, cell.RowIndex);
                int to = Math.Min(first + count, cell.RowIndex + cell.RowSpan);
                int col = cell.ColumnIndex;
                double y = lines[from - first];
                double width = edges[col + cell.ColumnSpan] - edges[col];
                double cellHeight = lines[to - first] - y;
                var content = cell.Content is null ? null : PropertyPathBinder.Evaluate(cell.Content, evaluator, rowContext);
                if (content is not null) probe?.ObserveCell(content, content.Style, evaluator, rowContext, namedStyles);
                var style = content is null ? Style.Default : StyleResolver.Resolve(content, evaluator, rowContext, namedStyles);
                var rich = content is TextBoxElement boxContent && TextElementRenderer.IsFormatted(boxContent);
                var value = rich ? new ResolvedText("") :
                    ResolvedText.From(content, evaluator, templates, rowContext, style.Format);
                var box = Rect(edges[col], y, width, cellHeight);
                if (StyleResolver.BackgroundBrush(style) is { } fill)
                {
                    result.Add(new DrawRectanglePrimitive { Bounds = box, Fill = fill, Pen = null, SourceElementId = table.Id });
                }
                int index = result.Count;
                var target = value.ApplyTo(
                    StyledText(value.Text, box, header, table.Id, style, to - from, cell.ColumnSpan), rowContext);
                if (rich && content is TextBoxElement textBox)
                {
                    formatted ??= new TextElementRenderer(evaluator, templates, measurer ?? new AverageWidthTextMeasurer());
                    target = formatted.ComposeCell(table.Id, cell, header ? -1 : recordIndex, textBox,
                        target, rowContext, style.Format, measuring: false);
                }
                result.Add(target);
                anchors.Add(cell, index);
                grid.Register(index, style.Border);
            }
            var owners = new int[template.Columns];
            for (int offset = 0; offset < count; offset++)
            {
                int row = first + offset;
                Array.Fill(owners, -1);
                foreach (var cell in cells)
                {
                    if (cell.RowIndex <= row && row < cell.RowIndex + cell.RowSpan)
                    {
                        Array.Fill(owners, anchors[cell], cell.ColumnIndex, cell.ColumnSpan);
                    }
                }
                grid.Row(owners, lines[offset], lines[offset + 1]);
            }
            drawn += blockHeight;
        }

        if (cursor < template.HeaderRows)
        {
            int count = Fit(cursor, template.HeaderRows, heights);
            if (count == 0)
            {
                next = cursor;
                return result;
            }
            DrawFragment(cursor, count, true, context, heights);
            cursor += count;
        }
        while (cursor >= template.HeaderRows && cursor < total && drawn < limit)
        {
            int detail = cursor - template.HeaderRows;
            int first = template.HeaderRows + detail % template.DetailRows;
            recordIndex = detail / template.DetailRows;
            var recordContext = new RowScopedContext(context, records[recordIndex]);
            var sizes = heights;
            if (growing.Length > 0)
            {
                sizes = (double[])heights.Clone();
                GrowRows(sizes, growing, false, template.HeaderRows, edges, evaluator, templates,
                    recordContext, namedStyles, measurer, table.Id, recordIndex, formatted);
            }
            int count = Fit(first, sizes.Length, sizes);
            if (drawn == 0 && template.HeaderRows > 0 && table.RepeatColumnHeaders)
            {
                drawn = heights.Take(template.HeaderRows).Sum();
                int withHeader = Fit(first, sizes.Length, sizes);
                drawn = 0;
                if (withHeader > 0)
                {
                    DrawFragment(0, template.HeaderRows, true, context, heights);
                    count = withHeader;
                }
            }
            if (count == 0) break;
            DrawFragment(first, count, false, recordContext, sizes);
            cursor += count;
        }
        height = Unit.FromMm(drawn);
        double bottom = bounds.Y.ToMm() + drawn;
        grid.Finish(bottom);
        consumed = cursor - Math.Max(0, start);
        next = cursor < total ? cursor : -1;
        return result;
    }

    private static DrawTextPrimitive StyledText(string text, Rectangle box, bool header, string id, Style style,
        int rowSpan = 1, int columnSpan = 1)
    {
        var padding = style.Padding ?? Thickness.Symmetric(Unit.FromMm(PadMm), Unit.Zero);
        var width = box.Width - padding.Horizontal;
        var height = box.Height - padding.Vertical;
        var bounds = new Rectangle(box.X + padding.Left, box.Y + padding.Top,
            width > Unit.Zero ? width : Unit.Zero, height > Unit.Zero ? height : Unit.Zero);
        var font = style.Font ?? new Font("Arial", 8.5, header ? FontStyle.Bold : FontStyle.Regular);
        var color = style.ForeColor ?? (header ? HeaderText : BodyText);
        return new DrawTextPrimitive
        {
            Text = text,
            RowRole = header ? RowKind.Header : RowKind.Detail,
            Bounds = bounds,
            Style = new TextStyle(font, color, style.HorizontalAlignment,
                style == Style.Default ? VerticalAlignment.Middle : style.VerticalAlignment, style.WordWrap),
            SourceElementId = id,
            TableCell = new TableCellLayout(box, Border.None, style.BackgroundColor ?? (header ? HeaderBg : null), padding, rowSpan, columnSpan)
        };
    }
}
