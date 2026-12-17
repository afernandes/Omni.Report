using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

/// <summary>
/// Renders a <see cref="TablixElement"/> as a banded table — the most common Tablix shape.
/// The header cells (row 0 of <see cref="TablixElement.Cells"/>) are drawn once; the detail
/// cells (row 1) form a template repeated for every row of the bound data source. The table
/// auto-grows downward and reports its actual height so the band layout accounts for it.
/// </summary>
/// <remarks>
/// Two shapes are covered: the flat table (static columns × data rows, equivalent to an RDL
/// <c>Table</c>) and the <b>matrix/crosstab</b> with <b>nested</b> row and column groups
/// (<see cref="RenderMatrixTile"/>) — outer levels span their children in an outline layout.
/// </remarks>
internal static partial class TablixRenderer
{
    private static readonly Color HeaderBg = Color.FromHex("#F1F5F9");   // slate-100
    private static readonly Color GridColor = Color.FromHex("#CBD5E1");  // slate-300
    private static readonly Color HeaderText = Color.FromHex("#0F172A"); // slate-900
    private static readonly Color BodyText = Color.FromHex("#1F2937");   // gray-800
    internal const double RowHeightMm = FlatTablixTemplate.DefaultHeightMm;
    private const double PadMm = 1.0;

    public static List<LayoutPrimitive> Render(
        TablixElement tablix,
        Rectangle bounds,
        IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> rows,
        ExpressionEvaluator ev,
        TemplateRenderer templates,
        IReportExpressionContext baseCtx,
        IReadOnlyDictionary<string, Style>? namedStyles,
        out Unit actualHeight,
        MatrixPlan? matrixPlan = null, ITextMeasurer? measurer = null, TextElementRenderer? formatted = null)
    {
        var list = new List<LayoutPrimitive>();
        actualHeight = bounds.Height;

        // RDL NoRowsMessage: an empty dataset shows a centred message in place of the grid (both modes).
        if (rows.Count == 0 && tablix.NoRowsMessage is { Length: > 0 } noRows)
        {
            // Older tables accepted bare expressions. Row templates use the explicit '=' marker
            // so ordinary messages such as "No orders" cannot be parsed as boolean expressions.
            string message = !tablix.HasCustomFlatRows || TemplateRenderer.HasPlaceholders(noRows)
                ? Resolve(ev, templates, noRows, baseCtx)
                : noRows.StartsWith('=') ? Resolve(ev, templates, noRows[1..], baseCtx) : noRows;
            list.Add(new DrawTextPrimitive
            {
                Text = message,
                Bounds = bounds,
                Style = new TextStyle(new Font("Arial", 9, FontStyle.Italic), BodyText,
                    HorizontalAlignment.Center, VerticalAlignment.Middle, WordWrap: true),
                SourceElementId = tablix.Id,
            });
            return list;
        }

        // Matrix / pivot mode: a row group AND a column group turn the Tablix into a crosstab
        // (any number of nested levels on each axis).
        if (tablix.RowGroups.Count >= 1 && tablix.ColumnGroups.Count >= 1)
        {
            return matrixPlan is null ? list : RenderMatrixTile(tablix, matrixPlan, bounds, ev, baseCtx, namedStyles,
                startRow: -1, maxHeight: Unit.Zero, startCol: -1, out _, out _, out actualHeight, measurer);
        }

        // Flat table mode: a header template row (row 0) plus one detail row (row 1) per record. The full render
        // delegates to the windowing core with sliceStart < 0 (draw every row) — RenderFlatSlice reuses the same
        // core to paginate a table taller than a page by row (mirrors the matrix path).
        return RenderFlatCore(tablix, bounds, rows, ev, templates, baseCtx, namedStyles,
            sliceStart: -1, sliceMaxHeightMm: 0, out _, out _, out actualHeight, measurer, formatted);
    }

    /// <summary>Renders a vertical SLICE of a FLAT table beginning at detail-row <paramref name="startRow"/> that
    /// fits within <paramref name="maxHeight"/>. The header row reprints atop each slice when
    /// <see cref="TablixElement.RepeatColumnHeaders"/> is true (default), so a flat table taller than a page
    /// continues across pages with its column headers intact. <paramref name="nextRow"/> is the first un-emitted
    /// detail row, or <c>-1</c> when the table is fully drawn.</summary>
    internal static List<LayoutPrimitive> RenderFlatSlice(
        TablixElement tablix,
        Rectangle bounds,
        IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> rows,
        ExpressionEvaluator ev,
        TemplateRenderer templates,
        IReportExpressionContext baseCtx,
        IReadOnlyDictionary<string, Style>? namedStyles,
        int startRow,
        Unit maxHeight,
        out int consumedRows,
        out int nextRow,
        out Unit sliceHeight, ITextMeasurer? measurer = null, TextElementRenderer? formatted = null)
        => RenderFlatCore(tablix, bounds, rows, ev, templates, baseCtx, namedStyles,
            Math.Max(0, startRow), maxHeight.ToMm(), out consumedRows, out nextRow, out sliceHeight, measurer, formatted);

    /// <summary>Flat-table renderer with row windowing. <paramref name="sliceStart"/> &lt; 0 draws every row (the
    /// classic full render); otherwise it draws <c>rows[windowStart..windowEnd]</c> — the rows that fit
    /// <paramref name="sliceMaxHeightMm"/> after the (optionally reprinted) header — and reports
    /// <paramref name="consumedRows"/>/<paramref name="nextRow"/> so the paginator can continue on the next page.
    /// <paramref name="actualHeight"/> is the emitted slice's height.</summary>
    private static List<LayoutPrimitive> RenderFlatCore(
        TablixElement tablix,
        Rectangle bounds,
        IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> rows,
        ExpressionEvaluator ev,
        TemplateRenderer templates,
        IReportExpressionContext baseCtx,
        IReadOnlyDictionary<string, Style>? namedStyles,
        int sliceStart,
        double sliceMaxHeightMm,
        out int consumedRows,
        out int nextRow,
        out Unit actualHeight, ITextMeasurer? measurer, TextElementRenderer? formatted)
    {
        var list = new List<LayoutPrimitive>();
        consumedRows = 0;
        nextRow = -1;
        actualHeight = Unit.Zero;

        if (UsesTemplate(tablix))
        {
            return RenderTemplateSlice(tablix, bounds, rows, ev, templates, baseCtx, namedStyles, sliceStart,
                sliceMaxHeightMm, out consumedRows, out nextRow, out actualHeight, measurer, formatted);
        }

        // Split cells into the header template (row 0) and the detail template (row 1), indexed by column.
        // Column count is the widest column index seen.
        var headerCells = new Dictionary<int, TablixCell>();
        var detailCells = new Dictionary<int, TablixCell>();
        int colCount = 0;
        foreach (var cell in tablix.Cells)
        {
            // A cell occupies ColumnSpan columns, so the grid is as wide as the furthest span reaches.
            colCount = Math.Max(colCount, cell.ColumnIndex + Math.Max(1, cell.ColumnSpan));
            if (cell.RowIndex == 0)
            {
                headerCells[cell.ColumnIndex] = cell;
            }
            else if (cell.RowIndex == 1)
            {
                detailCells[cell.ColumnIndex] = cell;
            }
        }

        double x0 = bounds.X.ToMm(), y0 = bounds.Y.ToMm(), w = bounds.Width.ToMm();
        if (colCount == 0 || w <= 1)
        {
            return list;
        }

        // Column left edges: proportional to ColumnWidths weights when supplied, else equal.
        double[] colLeft = ComputeColumnEdges(tablix.ColumnWidths, colCount, x0, w);

        // Row windowing: a full render (sliceStart < 0) draws every row; a slice draws rows[windowStart..windowEnd]
        // that fit maxHeight after the header. The header reprints atop each slice when RepeatColumnHeaders (the
        // default), so a flat table taller than a page continues with its column headers intact. Always emit ≥1
        // row per slice so pagination terminates even when a single row is taller than the remaining space.
        bool isSlice = sliceStart >= 0;
        bool hasHeader = headerCells.Count > 0;
        int windowStart = Math.Max(0, sliceStart);
        bool renderHeader = hasHeader && (!isSlice || windowStart == 0 || tablix.RepeatColumnHeaders);
        double effHeaderH = renderHeader ? RowHeightMm : 0;
        int windowCount = isSlice
            ? Math.Max(1, (int)Math.Floor((sliceMaxHeightMm - effHeaderH) / RowHeightMm))
            : rows.Count;
        int windowEnd = Math.Min(windowStart + windowCount, rows.Count);
        consumedRows = Math.Max(0, windowEnd - windowStart);
        nextRow = windowEnd < rows.Count ? windowEnd : -1;

        double y = y0;

        // Emits one template row honouring ColSpan, returning the set of column edges interior to a merged
        // cell (so the grid omits the vertical line that would cut through it).
        HashSet<int> EmitRow(Dictionary<int, TablixCell> cells, double rowY, bool bold, Color color, IReportExpressionContext ctx)
        {
            var interior = new HashSet<int>();
            for (int c = 0; c < colCount;)
            {
                cells.TryGetValue(c, out var cell);
                int span = cell is null ? 1 : Math.Clamp(cell.ColumnSpan, 1, colCount - c);
                EmitStyledCell(list, cell?.Content, Text(cell?.Content, ev, templates, ctx),
                    colLeft[c], rowY, colLeft[c + span] - colLeft[c], bold, color, ev, ctx, tablix.Id, namedStyles);
                for (int k = c + 1; k < c + span; k++)
                {
                    interior.Add(k);
                }
                c += span;
            }
            return interior;
        }

        var headerInterior = new HashSet<int>();
        if (renderHeader)
        {
            list.Add(Fill(x0, y, w, RowHeightMm, HeaderBg, tablix.Id));
            headerInterior = EmitRow(headerCells, y, bold: true, HeaderText, baseCtx);
            y += RowHeightMm;
        }

        var detailInterior = new HashSet<int>();
        for (int i = windowStart; i < windowEnd; i++)
        {
            var rowCtx = new RowScopedContext(baseCtx, rows[i]);
            detailInterior = EmitRow(detailCells, y, bold: false, BodyText, rowCtx);
            y += RowHeightMm;
        }

        double totalH = y - y0;
        var pen = new PenStyle(GridColor, Unit.FromPoint(0.5));
        int rowLines = (renderHeader ? 1 : 0) + consumedRows;
        for (int r = 0; r <= rowLines; r++)
        {
            double ly = y0 + r * RowHeightMm;
            list.Add(Line(x0, ly, x0 + w, ly, pen, tablix.Id));
        }
        // Outer vertical edges run full height; interior edges are split per band and skipped where they'd
        // cut through a horizontally-merged (ColSpan) cell.
        list.Add(Line(x0, y0, x0, y0 + totalH, pen, tablix.Id));
        list.Add(Line(colLeft[colCount], y0, colLeft[colCount], y0 + totalH, pen, tablix.Id));
        double detailTop = renderHeader ? y0 + RowHeightMm : y0;
        for (int c = 1; c < colCount; c++)
        {
            double lx = colLeft[c];
            bool hIn = renderHeader && headerInterior.Contains(c);
            bool dIn = detailInterior.Contains(c);
            if (!hIn && !dIn)
            {
                list.Add(Line(lx, y0, lx, y0 + totalH, pen, tablix.Id)); // common case: full-height line
                continue;
            }
            if (renderHeader && !hIn)
            {
                list.Add(Line(lx, y0, lx, y0 + RowHeightMm, pen, tablix.Id));
            }
            if (!dIn)
            {
                list.Add(Line(lx, detailTop, lx, y0 + totalH, pen, tablix.Id));
            }
        }

        actualHeight = Unit.FromMm(totalH);
        return list;
    }

    /// <summary>Draws a window of prepared rows and physical columns. Negative offsets draw the full matrix.</summary>
    internal static List<LayoutPrimitive> RenderMatrixTile(
        TablixElement tablix, MatrixPlan matrix, Rectangle bounds, ExpressionEvaluator ev,
        IReportExpressionContext baseCtx, IReadOnlyDictionary<string, Style>? namedStyles,
        int startRow, Unit maxHeight, int startCol, out int nextRow, out int nextCol, out Unit actualHeight, ITextMeasurer? measurer = null)
    {
        TextElementRenderer? formatted = null;
        var list = new List<LayoutPrimitive>();
        var measures = matrix.Measures;
        var rowLeaves = matrix.RowLeaves;
        var colLeaves = matrix.ColumnLeaves;
        var plan = matrix.BodyRows;
        int nRowLevels = matrix.RowLevels, nColLevels = matrix.ColumnLevels;
        int totalCols = nRowLevels + matrix.PhysicalColumnCount;
        var corner = tablix.Cells.LastOrDefault(c => c.RowIndex == 0 && c.ColumnIndex == 0)?.Content;
        string cornerText = (corner as LabelElement)?.Text ?? string.Empty;
        double x0 = bounds.X.ToMm(), y0 = bounds.Y.ToMm(), w = bounds.Width.ToMm();

        // Column tiling (horizontal pagination): when MinColumnWidth is set and the columns no longer fit the
        // available width at that minimum, render only a WINDOW of value columns (those that fit beside the row
        // headers) and report nextCol so the paginator can continue the rest on a horizontal tile (SSRS "Across
        // then Down"). Otherwise every column shares the width equally (classic squeeze-to-fit). Tiling is opt-in
        // and only engaged when the paginator asks for a column window (startCol >= 0); the full one-shot
        // render keeps all columns.
        double minColMm = tablix.MinColumnWidth.ToMm();
        bool tiling = startCol >= 0 && minColMm > 0 && totalCols * minColMm > w + 0.01;
        // If even the row headers and one value cannot fit at the requested minimum, keep that value on the page.
        double colW = tiling ? Math.Min(minColMm, Math.Max(0, w) / (nRowLevels + 1)) : w / totalCols;
        int colsPerTile = tiling
            ? Math.Max(1, (int)Math.Floor((w + 0.01) / minColMm) - nRowLevels)
            : matrix.PhysicalColumnCount;
        if (tiling && colsPerTile >= measures.Length)
        {
            colsPerTile -= colsPerTile % measures.Length;
        }
        int colStart = tiling ? Math.Min(Math.Max(0, startCol), matrix.PhysicalColumnCount) : 0;
        int colEnd = Math.Min(colStart + colsPerTile, matrix.PhysicalColumnCount);
        int consumedCols = colEnd - colStart;
        nextCol = tiling && colEnd < matrix.PhysicalColumnCount ? colEnd : -1;
        int tileCols = nRowLevels + consumedCols;     // row-header columns + the windowed value columns
        double tileW = tileCols * colW;                // actual rendered width of this tile (== w when not tiling)
        int headerRows = matrix.HeaderRows;
        double headerH = headerRows * RowHeightMm;
        // On-page x of value column `vIdx` (shifted so the window starts right after the row headers).
        double Vx(int vIdx) => x0 + (nRowLevels + (vIdx - colStart)) * colW;

        // Choose the window: the whole plan for a full render, or a page-sized slice from startRow. A slice
        // reprints the header (unless RepeatColumnHeaders is off on a continuation) and always emits ≥1 row.
        bool isSlice = startRow >= 0;
        bool renderHeader = !isSlice || startRow == 0 || tablix.RepeatColumnHeaders;
        double effHeaderH = renderHeader ? headerH : 0;
        int windowStart = isSlice ? Math.Min(startRow, plan.Count) : 0;
        int windowCount = isSlice
            ? Math.Max(1, (int)Math.Floor((maxHeight.ToMm() - effHeaderH) / RowHeightMm))
            : plan.Count - windowStart;
        int windowEnd = Math.Min(windowStart + windowCount, plan.Count);
        int visibleRows = windowEnd - windowStart;

        var cornerStyle = corner is null ? Style.Default :
            StyleResolver.Resolve(PropertyPathBinder.Evaluate(corner, ev, baseCtx), ev, baseCtx, namedStyles);
        var edgeWriter = cornerStyle.Border is not null || measures.Any(m => m.Style.Border is not null ||
            m.Template is { ConditionalFormats.Count: > 0 } or { PropertyExpressions.Count: > 0 })
            ? new TablixEdgeWriter(list, Enumerable.Range(0, tileCols + 1).Select(c => x0 + c * colW).ToArray(), tablix.Id)
            : null;
        var owners = new int[tileCols];
        // Header band (corner + column-header rows). Reprinted at the top of each slice when enabled. Only the
        // windowed value columns [colStart, colEnd) are drawn, shifted to sit right after the row headers (Vx).
        if (renderHeader)
        {
            list.Add(Fill(x0, y0, tileW, headerH, HeaderBg, tablix.Id));
            if (StyleResolver.BackgroundBrush(cornerStyle) is { } cornerBrush)
            {
                list.Add(FillBrush(x0, y0, colW, RowHeightMm, cornerBrush, tablix.Id));
            }
            int cornerIndex = list.Count;
            list.Add(cornerStyle == Style.Default
                ? CellText(cornerText, x0, y0, colW, bold: true, HeaderText, tablix.Id)
                : StyledText(cornerText, Rect(x0, y0, colW, RowHeightMm), true, tablix.Id, cornerStyle));
            if (edgeWriter is not null)
            {
                edgeWriter.Register(cornerIndex, cornerStyle.Border);
                Array.Fill(owners, -1);
                for (int r = 0; r < headerRows; r++)
                {
                    owners[0] = r == 0 ? cornerIndex : -1;
                    edgeWriter.Row(owners, y0 + r * RowHeightMm, y0 + (r + 1) * RowHeightMm);
                }
            }

            // Column headers: leaf columns get each level's value spanning the columns it covers (true span,
            // clamped to the window); a subtotal/grand column gets one label.
            int vh = colStart;
            while (vh < colEnd)
            {
                if (matrix.GetColumn(vh).IsSubtotal)
                {
                    int span = Math.Min(measures.Length - vh % measures.Length, colEnd - vh);
                    list.Add(CellText(matrix.GetColumn(vh).Label, Vx(vh), y0, span * colW, bold: true, HeaderText, tablix.Id));
                    vh += span;
                    continue;
                }
                int runEnd = vh; // a maximal run of consecutive leaf columns within the window, spanned per level
                while (runEnd + 1 < colEnd && !matrix.GetColumn(runEnd + 1).IsSubtotal) runEnd++;
                for (int cl = 0; cl < nColLevels; cl++)
                {
                    int k = vh;
                    while (k <= runEnd)
                    {
                        var path = colLeaves[matrix.GetColumn(k).Leaf];
                        int span = 1;
                        while (k + span <= runEnd && SamePrefix(path, colLeaves[matrix.GetColumn(k + span).Leaf], cl))
                        {
                            span++;
                        }
                        list.Add(CellText(colLeaves[matrix.GetColumn(k).Leaf][cl], Vx(k), y0 + cl * RowHeightMm,
                            span * colW, bold: true, HeaderText, tablix.Id));
                        k += span;
                    }
                }
                vh = runEnd + 1;
            }
            if (measures.Length > 1)
            {
                for (int column = colStart; column < colEnd; column++)
                {
                    list.Add(CellText(measures[column % measures.Length].Title, Vx(column), y0 + nColLevels * RowHeightMm,
                        colW, bold: true, HeaderText, tablix.Id));
                }
            }
        }

        // Render the windowed body rows. The merged-look row headers reset at the window top so a continuation
        // page redraws each group's label (SSRS RepeatOnNewPage semantics for row-group headers).
        double y = y0 + effHeaderH;
        string[]? previousPath = null;
        int sharedLevels = 0;
        for (int k = windowStart; k < windowEnd; k++)
        {
            if (edgeWriter is not null) Array.Fill(owners, -1);
            var rowPlan = plan[k];
            if (rowPlan.IsTotal)
            {
                list.Add(Fill(x0, y, tileW, RowHeightMm, HeaderBg, tablix.Id));
                list.Add(CellText(rowPlan.Label, x0, y, nRowLevels * colW, bold: true, HeaderText, tablix.Id));
                for (int vIdx = colStart; vIdx < colEnd; vIdx++)
                {
                    var value = matrix.GetValue(rowPlan.Start, rowPlan.End, vIdx);
                    var format = measures[vIdx % measures.Length].Format;
                    list.Add(CellText(FormatNumber(value, format, baseCtx.Culture), Vx(vIdx), y, colW,
                        bold: true, HeaderText, tablix.Id) with
                    { SemanticValue = value });
                }
                sharedLevels = Math.Min(sharedLevels, rowPlan.ResetLevel);
            }
            else
            {
                int i = rowPlan.Leaf;
                for (int rl = 0; rl < nRowLevels; rl++)
                {
                    if (rl >= sharedLevels || previousPath is null || !SamePrefix(previousPath, rowLeaves[i], rl))
                    {
                        list.Add(CellText(rowLeaves[i][rl], x0 + rl * colW, y, colW, bold: true, HeaderText, tablix.Id));
                    }
                }
                previousPath = rowLeaves[i];
                sharedLevels = nRowLevels;
                for (int vIdx = colStart; vIdx < colEnd; vIdx++)
                {
                    bool sub = matrix.GetColumn(vIdx).IsSubtotal;
                    double cellX = Vx(vIdx);
                    var measure = measures[vIdx % measures.Length];
                    var cellVal = matrix.GetValue(i, i, vIdx);
                    // Per-cell style: when the template carries conditional formats, evaluate them against THIS cell's
                    // aggregate (exposed as `Value` / `Fields.Value`) so e.g. negative cells turn red or high cells
                    // fill amber. No CF → the static template style/fill (cheap path). Subtotals keep the header look.
                    var cellStyle = measure.Style;
                    var cellBrush = measure.Background;
                    if (!sub && measure.Template is { } template &&
                        (template.ConditionalFormats.Count > 0 || template.PropertyExpressions.Count > 0))
                    {
                        var valueContext = new ValueScopedContext(baseCtx, cellVal);
                        var resolved = PropertyPathBinder.Evaluate(template, ev, valueContext);
                        cellStyle = StyleResolver.Resolve(resolved, ev, valueContext, namedStyles);
                        cellBrush = StyleResolver.BackgroundBrush(cellStyle);
                    }
                    // FILL (solid or 2-colour gradient) drawn first so the value sits on top.
                    if (!sub && cellBrush is not null)
                    {
                        list.Add(FillBrush(cellX, y, colW, RowHeightMm, cellBrush, tablix.Id));
                    }
                    string value = FormatNumber(cellVal, cellStyle.Format ?? measure.Format, baseCtx.Culture);
                    if (edgeWriter is not null && !sub)
                    {
                        owners[nRowLevels + vIdx - colStart] = list.Count;
                        edgeWriter.Register(list.Count, cellStyle.Border);
                    }
                    // A numeric format alone must not change the baseline relative to row labels.
                    bool formatOnly = cellStyle == Style.Default || cellStyle with { Format = null } == Style.Default;
                    var text = sub || formatOnly && edgeWriter is null
                        ? CellText(value, cellX, y, colW, sub, sub ? HeaderText : BodyText, tablix.Id)
                        : StyledText(value, Rect(cellX, y, colW, RowHeightMm), false, tablix.Id,
                            formatOnly ? Style.Default : cellStyle);
                    if (!sub && measure.Template is { } box && (box.Paragraphs.Count > 0 || box.TextRuns.Count > 0))
                    {
                        formatted ??= new TextElementRenderer(ev, new TemplateRenderer(ev), measurer ?? new AverageWidthTextMeasurer());
                        text = formatted.Compose(box, text, new ValueScopedContext(baseCtx, cellVal), measure.Format, resize: false);
                    }
                    else
                    {
                        text = text with { SemanticValue = cellVal };
                    }
                    list.Add(text with { Drillthrough = matrix.DetailAt(i, vIdx) });
                }
            }
            edgeWriter?.Row(owners, y, y + RowHeightMm);
            y += RowHeightMm;
        }

        double sliceH = effHeaderH + visibleRows * RowHeightMm;
        if (edgeWriter is not null)
        {
            edgeWriter.Finish(y);
        }
        else
        {
            var pen = new PenStyle(GridColor, Unit.FromPoint(0.5));
            int gridRows = (renderHeader ? headerRows : 0) + visibleRows;
            for (int r = 0; r <= gridRows; r++)
            {
                double ly = y0 + r * RowHeightMm;
                list.Add(Line(x0, ly, x0 + tileW, ly, pen, tablix.Id));
            }
            for (int c = 0; c <= tileCols; c++)
            {
                double lx = x0 + c * colW;
                list.Add(Line(lx, y0, lx, y0 + sliceH, pen, tablix.Id));
            }
        }

        nextRow = windowEnd < plan.Count ? windowEnd : -1;
        actualHeight = Unit.FromMm(sliceH);
        return list;
    }

    private static object? EvalSort(ExpressionEvaluator ev, string expr, IReportExpressionContext? ctx)
    {
        if (ctx is null)
        {
            return null;
        }
        try
        {
            return ev.Evaluate(expr, ctx);
        }
        // A bad SortExpression must not break the render — fall back to data order for that pair.
        catch (Exception ex) when (ex is ExpressionParseException or ExpressionEvaluationException)
        {
            return null;
        }
    }

    // Orders sort keys by natural type when possible: same-typed comparables (DateTime/decimal/…) compare
    // directly; otherwise numeric when both parse as numbers, else ordinal string. Nulls sort first.
    private static int CompareSortValues(object? a, object? b)
    {
        if (a is null)
        {
            return b is null ? 0 : -1;
        }
        if (b is null)
        {
            return 1;
        }
        // Same runtime type that's comparable (DateTime, decimal, …) → natural order. Strings are excluded
        // so they use the ordinal path below (string.CompareTo is culture-sensitive).
        if (a is not string && b is not string && a.GetType() == b.GetType() && a is IComparable cmp)
        {
            return cmp.CompareTo(b);
        }
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var sa = Convert.ToString(a, inv) ?? string.Empty;
        var sb = Convert.ToString(b, inv) ?? string.Empty;
        if (double.TryParse(sa, System.Globalization.NumberStyles.Any, inv, out var da)
            && double.TryParse(sb, System.Globalization.NumberStyles.Any, inv, out var db))
        {
            return da.CompareTo(db);
        }
        return string.Compare(sa, sb, StringComparison.Ordinal);
    }

    internal static string FormatNumber(decimal v, string? format, System.Globalization.CultureInfo culture)
    {
        try
        {
            return string.Format(culture, "{0:" + (string.IsNullOrEmpty(format) ? "N2" : format) + "}", v);
        }
        // A malformed format string ("{0:", "Q9") falls back to the plain number instead of aborting the
        // render — same guard, and same exception, as SafeLabel below.
        catch (FormatException)
        {
            return v.ToString(culture);
        }
    }

    /// <summary>Formats a user-supplied total label ("Total {0}") with the group value. A malformed
    /// template ("Total {1}", "Total {") would otherwise make <see cref="string.Format(IFormatProvider,
    /// string, object?)"/> throw and abort the whole render — so we fall back to the raw template, mirroring
    /// <see cref="FormatNumber"/>'s defensive guard.</summary>
    private static string SafeLabel(string format, string arg, System.Globalization.CultureInfo culture)
    {
        try
        {
            return string.Format(culture, format, arg);
        }
        catch (FormatException)
        {
            return format;
        }
    }

    /// <summary>Returns the <paramref name="colCount"/>+1 column boundary x-coordinates across
    /// <paramref name="totalW"/> starting at <paramref name="x0"/>. Honours relative
    /// <paramref name="weights"/> when present (zero/missing entries fall back to the average
    /// weight so a partial spec still produces sane columns); otherwise splits equally.</summary>
    private static double[] ComputeColumnEdges(
        Reporting.Common.EquatableArray<double> weights, int colCount, double x0, double totalW)
    {
        var edges = new double[colCount + 1];
        var w = FlatTablixTemplate.ResolveWeights(weights, colCount);
        double total = w.Sum();
        double acc = 0;
        edges[0] = x0;
        for (int c = 0; c < colCount; c++)
        {
            acc += w[c];
            edges[c + 1] = x0 + totalW * acc / total;
        }
        return edges;
    }

    private static string Text(ReportElement? content, ExpressionEvaluator ev, TemplateRenderer templates, IReportExpressionContext ctx)
        => content switch
        {
            LabelElement lbl => lbl.Text ?? string.Empty,
            TextBoxElement tb => Resolve(ev, templates, tb.Expression, ctx, tb.Style.Format),
            _ => string.Empty,
        };

    private static string Resolve(ExpressionEvaluator ev, TemplateRenderer templates, string expr, IReportExpressionContext ctx, string? elementFormat = null)
    {
        if (string.IsNullOrEmpty(expr))
        {
            return string.Empty;
        }
        // SSRS-style Format property: a single-value cell ("{Fields.preco}" or a lone expression) with no
        // inline ":format" honours the cell's Format. Mirrors BandRenderer.ResolveText so a flat Tablix
        // cell formats the same as a band textbox.
        if (!string.IsNullOrEmpty(elementFormat))
        {
            var single = TemplateRenderer.TryGetSingleExpression(expr, out var inner) ? inner
                : !TemplateRenderer.HasPlaceholders(expr) ? expr
                : null;
            if (single is not null)
            {
                try
                {
                    return ValueFormatter.Format(ev.Evaluate(single, ctx), elementFormat, ctx.Culture);
                }
                catch (ExpressionParseException)
                {
                    return expr;
                }
            }
        }
        if (TemplateRenderer.HasPlaceholders(expr))
        {
            return templates.Render(expr, ctx);
        }
        try
        {
            var v = ev.Evaluate(expr, ctx);
            return v is null ? string.Empty : Convert.ToString(v, ctx.Culture) ?? string.Empty;
        }
        catch (ExpressionParseException)
        {
            // Not an expression — treat as a literal label (mirrors BandRenderer.ResolveText).
            return expr;
        }
    }

    private static DrawRectanglePrimitive Fill(double xMm, double yMm, double wMm, double hMm, Color color, string? id)
        => new()
        {
            Bounds = Rect(xMm, yMm, wMm, hMm),
            Fill = new BrushStyle(color),
            Pen = null,
            SourceElementId = id,
        };

    // Fill with an arbitrary brush (solid or gradient) — used for value-cell backgrounds from the body template.
    private static DrawRectanglePrimitive FillBrush(double xMm, double yMm, double wMm, double hMm, BrushStyle brush, string? id)
        => new()
        {
            Bounds = Rect(xMm, yMm, wMm, hMm),
            Fill = brush,
            Pen = null,
            SourceElementId = id,
        };

    internal static DrawLinePrimitive Line(double x1, double y1, double x2, double y2, PenStyle pen, string? id)
        => new()
        {
            From = new Point(Unit.FromMm(x1), Unit.FromMm(y1)),
            To = new Point(Unit.FromMm(x2), Unit.FromMm(y2)),
            Pen = pen,
            Bounds = Rect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1)),
            SourceElementId = id,
        };

    private static DrawTextPrimitive CellText(string text, double xMm, double yMm, double wMm, bool bold, Color color,
        string? id, Style? cellStyle = null)
    {
        // cellStyle (the resolved body template) overrides the matrix defaults per property when present.
        var font = cellStyle?.Font ?? new Font("Arial", 8.5, bold ? FontStyle.Bold : FontStyle.Regular);
        var fg = cellStyle?.ForeColor ?? color;
        var align = cellStyle?.HorizontalAlignment ?? HorizontalAlignment.Left;
        var style = new TextStyle(font, fg, align, VerticalAlignment.Middle, WordWrap: false);
        return new DrawTextPrimitive
        {
            Text = text ?? string.Empty,
            Bounds = Rect(xMm + PadMm, yMm, Math.Max(0, wMm - 2 * PadMm), RowHeightMm),
            Style = style,
            SourceElementId = id,
        };
    }

    // Emits a flat-table cell honouring the content's EFFECTIVE style — its own Style overlaid with any
    // matching conditional format (shared StyleResolver). So a cell can be bold / coloured / right-aligned
    // AND conditionally highlighted: e.g. negative values in red text over a background fill, like a band
    // textbox. Falls back to the table defaults per property when the cell leaves it unset.
    private static Border? EmitStyledCell(List<LayoutPrimitive> list, ReportElement? content, string text,
        double xMm, double yMm, double wMm, bool defaultBold, Color defaultColor,
        ExpressionEvaluator ev, IReportExpressionContext ctx, string? id,
        IReadOnlyDictionary<string, Style>? namedStyles = null, double heightMm = RowHeightMm)
    {
        var s = content is null ? null : StyleResolver.Resolve(content, ev, ctx, namedStyles);
        // Honour the cell's gradient (BackgroundColor → BackgroundGradientEndColor) — not just the solid start — so Tablix cells match band fills.
        if (s is not null && StyleResolver.BackgroundBrush(s) is { } bgBrush)
        {
            list.Add(new DrawRectanglePrimitive
            {
                Bounds = Rect(xMm, yMm, wMm, heightMm),
                Fill = bgBrush,
                Pen = null,
                SourceElementId = id,
            });
        }
        var font = s?.Font ?? new Font("Arial", 8.5, defaultBold ? FontStyle.Bold : FontStyle.Regular);
        var align = s?.HorizontalAlignment ?? HorizontalAlignment.Left;
        var style = new TextStyle(font, s?.ForeColor ?? defaultColor, align, VerticalAlignment.Middle, WordWrap: content is TextBoxElement { CanGrow: true });
        list.Add(new DrawTextPrimitive
        {
            Text = text ?? string.Empty,
            Bounds = Rect(xMm + PadMm, yMm, Math.Max(0, wMm - 2 * PadMm), heightMm),
            Style = style,
            SourceElementId = id,
        });
        return s?.Border;
    }

    private static Rectangle Rect(double xMm, double yMm, double wMm, double hMm)
        => new(Unit.FromMm(xMm), Unit.FromMm(yMm), Unit.FromMm(Math.Max(0, wMm)), Unit.FromMm(Math.Max(0, hMm)));
}
