using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

internal static partial class TablixRenderer
{
    // The cursor counts physical rows of the original table. Reprinted headers consume page space only.
    private static List<LayoutPrimitive> RenderTemplateSlice(
        TablixElement table, Rectangle bounds, IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> records,
        ExpressionEvaluator evaluator, TemplateRenderer templates, IReportExpressionContext context,
        IReadOnlyDictionary<string, Style>? namedStyles, int start, double maxHeightMm,
        out int consumed, out int next, out Unit height)
    {
        var result = new List<LayoutPrimitive>();
        var template = new FlatTablixTemplate(table);
        int total = template.PhysicalRows(records.Count);
        int cursor = Math.Max(0, start);
        consumed = 0;
        next = -1;
        height = Unit.Zero;
        if (cursor >= total || template.Columns == 0 || bounds.Width.ToMm() <= 1)
        {
            return result;
        }

        // Geometry is stored in whole mils; allow half a mil when testing an exact fit.
        int capacity = start < 0 ? total : Math.Max(1, (int)Math.Floor((maxHeightMm + 0.0127) / RowHeightMm));
        double rowHeight = start < 0 ? RowHeightMm : Math.Min(RowHeightMm, maxHeightMm);
        var edges = ComputeColumnEdges(table.ColumnWidths, template.Columns, bounds.X.ToMm(), bounds.Width.ToMm());
        var pen = new PenStyle(GridColor, Unit.FromPoint(0.5));
        var borders = new List<LayoutPrimitive>();
        int drawn = 0;

        // A fragment has its own closed border. On continuation, a clipped cell displays its anchor's
        // content again, resolved against the same record, with no internal grid lines through the merge.
        void DrawFragment(int first, int count, bool header, IReportExpressionContext rowContext)
        {
            double top = bounds.Y.ToMm() + drawn * rowHeight;
            if (header)
            {
                result.Add(Fill(edges[0], top, bounds.Width.ToMm(), count * rowHeight, HeaderBg, table.Id));
            }
            var cells = template.Cells.Where(c => c.RowIndex < first + count &&
                (long)c.RowIndex + c.RowSpan > first).ToArray();
            foreach (var cell in cells)
            {
                int from = Math.Max(first, cell.RowIndex);
                int to = Math.Min(first + count, cell.RowIndex + cell.RowSpan);
                int col = cell.ColumnIndex;
                double y = top + (from - first) * rowHeight;
                double width = edges[col + cell.ColumnSpan] - edges[col];
                double cellHeight = (to - from) * rowHeight;
                var border = EmitStyledCell(result, cell.Content, Text(cell.Content, evaluator, templates, rowContext),
                    edges[col], y, width, header, header ? HeaderText : BodyText, evaluator, rowContext, table.Id,
                    namedStyles, cellHeight);
                if (border is not null)
                {
                    ShapeRenderer.EmitBorder(borders, border, Rect(edges[col], y, width, cellHeight), table.Id);
                }
            }

            DrawFragmentGrid(result, cells, edges, first, count, top, rowHeight, pen, table.Id);
            drawn += count;
        }

        if (cursor >= template.HeaderRows && template.HeaderRows > 0 && table.RepeatColumnHeaders &&
            template.HeaderRows < capacity)
        {
            DrawFragment(0, template.HeaderRows, true, context);
        }
        if (cursor < template.HeaderRows)
        {
            int count = Math.Min(template.HeaderRows - cursor, capacity);
            DrawFragment(cursor, count, true, context);
            cursor += count;
        }
        while (drawn < capacity && cursor < total)
        {
            int detail = cursor - template.HeaderRows;
            int offset = detail % template.DetailRows;
            int count = Math.Min(capacity - drawn, template.DetailRows - offset);
            var recordContext = new RowScopedContext(context, records[detail / template.DetailRows]);
            DrawFragment(template.HeaderRows + offset, count, false, recordContext);
            cursor += count;
        }
        height = Unit.FromMm(drawn * rowHeight);
        double bottom = bounds.Y.ToMm() + drawn * rowHeight;
        result.Add(Line(edges[0], bottom, edges[^1], bottom, pen, table.Id));
        result.AddRange(borders);
        consumed = cursor - Math.Max(0, start);
        next = cursor < total ? cursor : -1;
        return result;
    }

    private static void DrawFragmentGrid(List<LayoutPrimitive> result, TablixCell[] cells, double[] edges,
        int first, int count, double top, double rowHeight, PenStyle pen, string id)
    {
        var owners = new TablixCell?[edges.Length - 1];
        for (int offset = 0; offset < count; offset++)
        {
            int row = first + offset;
            double y = top + offset * rowHeight;
            Array.Clear(owners);
            foreach (var cell in cells)
            {
                if (cell.RowIndex <= row && row < cell.RowIndex + cell.RowSpan)
                {
                    Array.Fill(owners, cell, cell.ColumnIndex, cell.ColumnSpan);
                }
            }
            int segment = 0;
            for (int col = 0; col < owners.Length; col++)
            {
                var owner = owners[col];
                if (owner is null || owner.ColumnIndex == col)
                {
                    result.Add(Line(edges[col], y, edges[col], y + rowHeight, pen, id));
                }
                if (offset != 0 && owner is not null && owner.RowIndex < row)
                {
                    if (segment < col)
                    {
                        result.Add(Line(edges[segment], y, edges[col], y, pen, id));
                    }
                    segment = col + 1;
                }
            }
            if (segment < owners.Length)
            {
                result.Add(Line(edges[segment], y, edges[^1], y, pen, id));
            }
            result.Add(Line(edges[^1], y, edges[^1], y + rowHeight, pen, id));
        }
    }
}
