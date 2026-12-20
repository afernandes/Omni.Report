using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Internal;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using MatrixPlans = System.Collections.Generic.Dictionary<Reporting.Elements.ReportElement, Reporting.Layout.Internal.TablixRenderer.MatrixPlan>;

namespace Reporting.Layout.Pagination;

/// <summary>Emits measured bands and their fragments into the active pass.</summary>
internal sealed partial class BandEmitter(
    PageAccumulator page,
    BandRenderer renderer,
    ReportExpressionContext ctx,
    PageFlow flow,
    Func<IBand, IReportExpressionContext, bool> isVisible,
    CancellationToken cancellationToken)
{
    internal void BeginReport(ReportDefinition def)
    {
        // Page 1 starts with the Report Header (banner that appears only once), followed by the Page Header
        // (which repeats on every subsequent page break too). A Report Header taller than a column — e.g. a
        // large crosstab placed here to render ONCE — is split element-by-element across pages (its matrix
        // paginates by row) instead of overflowing.
        if (def.ReportHeader is { } reportHeader && isVisible(reportHeader, ctx))
        {
            var height = renderer.MeasureAndPrepareMatrices(reportHeader, ctx, out var headerPlans);
            if (height > page.FullColumnHeight || RequiresColumnTiling(reportHeader.Elements))
            {
                flow.EmitPageHeader();
                EmitBandSplit(reportHeader, height, headerPlans);
            }
            else
            {
                var layout = renderer.Render(reportHeader, page.Origin, ctx, headerPlans, width: def.PageSetup.ContentWidth);
                page.Emit(layout.Primitives, layout.Height);
                flow.EmitPageHeader();
            }
        }
        else
        {
            flow.EmitPageHeader();
        }
        page.MarkColumnTop(); // snake columns begin below the report/page header
    }

    internal void EndReport(ReportDefinition def, bool emittedDetail)
    {
        // RDL Detail.PageBreak.End / StartAndEnd → break AFTER the last detail row.
        if ((def.Detail.PageBreak == PageBreak.End || def.Detail.PageBreak == PageBreak.StartAndEnd)
            && emittedDetail)
        {
            flow.BreakPage();
        }

        // Report footer
        if (def.ReportFooter is { } reportFooter && isVisible(reportFooter, ctx))
        {
            // RDL ReportFooter.PageBreak.Start / StartAndEnd → footer on its own page.
            if (reportFooter.PageBreak is PageBreak.Start or PageBreak.StartAndEnd)
            {
                flow.StartSection();
            }
            EmitFlowBand(reportFooter);
        }

        flow.EmitPageFooter();
    }

    /// <summary>Synthesizes a single-row DetailBand containing a centered Label with the
    /// configured NoRowsMessage. Width spans the body area; height is sized so the message
    /// is visually prominent (matches Crystal / SSRS conventions where the message takes
    /// the place the data would occupy).</summary>
    internal void EmitNoRows(ReportDefinition def, string message)
    {
        var body = def.PageSetup.PageWidth - def.PageSetup.Margins.Left - def.PageSetup.Margins.Right;
        var height = Unit.FromMm(12);
        var label = new Elements.LabelElement
        {
            Text = message,
            Bounds = new Geometry.Rectangle(Unit.Zero, Unit.Zero, body, height),
            Style = Styling.Style.Default with
            {
                HorizontalAlignment = Styling.HorizontalAlignment.Center,
                VerticalAlignment = Styling.VerticalAlignment.Middle,
            },
        };
        EmitMeasured(new DetailBand(height, EquatableArray.Create<ReportElement>(label)), height);
    }

    internal void OpenGroup(GroupBand group, int depth)
    {
        if (group.Header is null)
        {
            return;
        }
        using var selection = ctx.UseGroup(depth);
        if (!isVisible(group, ctx) || !isVisible(group.Header, ctx)) return;
        var height = renderer.MeasureAndPrepareMatrices(group.Header, ctx, out var plans);
        flow.EnsureRoom(height);
        var layout = renderer.Render(group.Header, page.Origin, ctx, plans, width: page.ColumnWidth);
        page.Emit(flow.Sections.Header(layout.Primitives, depth, continuation: false), layout.Height);
        // Register AFTER the first emission (so the EnsureRoom above can't reprint a not-yet-emitted header).
        flow.RegisterHeader(group);
    }

    internal void CloseGroup(GroupBand group, int depth)
    {
        // The group is closing — stop reprinting its header (regardless of whether it has a footer).
        flow.UnregisterHeader(group);
        using var selection = ctx.UseGroup(depth);
        bool visible = isVisible(group, ctx);
        if (visible && group.Footer is not null && isVisible(group.Footer, ctx))
        {
            EmitWhole(group.Footer);
        }

        flow.Sections.Close(depth);
        if (!visible) return;

        // RDL PageBreak End/StartAndEnd/Between → break after this group instance closes.
        var brk = group.EffectivePageBreak();
        if (brk is PageBreak.End or PageBreak.StartAndEnd or PageBreak.Between)
        {
            flow.BreakPage();
        }
    }

    internal int? MainDetailDepth { get; set; }

    private void EmitContent(IEnumerable<LayoutPrimitive> primitives, Unit height, bool isLabel = false)
    {
        page.FirstDetailDepth ??= MainDetailDepth;
        page.Emit(flow.Sections.Content(primitives), height, isLabel);
    }

    internal void EmitLabel(DetailBand detail, Reporting.Paper.LabelLayout labels)
    {
        var gap = flow.ReserveLabel(labels.Height, labels.RowSpacing);
        var origin = new Point(page.Origin.X, page.CurrentY + gap);
        var cell = new Rectangle(origin.X, origin.Y, page.ColumnWidth, labels.Height);
        var layout = renderer.Render(detail, origin, ctx, width: page.ColumnWidth);
        EmitContent(layout.Primitives.Select(p => ClipToLabel(p, cell)), labels.Height + gap, isLabel: true);
    }

    private static LayoutPrimitive ClipToLabel(LayoutPrimitive primitive, Rectangle cell)
    {
        if (primitive.ClipBounds is null)
        {
            return primitive with { ClipBounds = cell };
        }
        return primitive with
        {
            AdditionalClips = new EquatableArray<CanvasClip>([.. primitive.AdditionalClips, new CanvasClip(cell, Unit.Zero)])
        };
    }

    internal void EmitFlowBand(IBand band)
    {
        var height = renderer.MeasureAndPrepareMatrices(band, ctx, out var plans);
        if (height > page.FullColumnHeight || RequiresColumnTiling(band.Elements))
        {
            EmitBandSplit(band, height, plans);
            return;
        }
        EmitMeasured(band, height, plans);
    }

    internal void EmitWhole(IBand band)
    {
        var height = renderer.MeasureAndPrepareMatrices(band, ctx, out var plans);
        EmitMeasured(band, height, plans);
    }

    private void EmitMeasured(IBand band, Unit height, MatrixPlans? plans = null)
    {
        flow.EnsureRoom(height);
        var layout = renderer.Render(band, page.Origin, ctx, plans, width: page.ColumnWidth);
        EmitContent(layout.Primitives, layout.Height);
    }

    private static bool RequiresColumnTiling(EquatableArray<ReportElement> elements)
    {
        // This check runs for every detail row. Indexing avoids boxing the collection and its enumerator.
        for (int index = 0; index < elements.Count; index++)
        {
            if (IsColumnTilingMatrix(elements[index])) return true;
        }
        return false;
    }

    /// <summary>A matrix that opts into horizontal column tiling (<see cref="Elements.TablixElement.MinColumnWidth"/>
    /// set, and not KeepTogether). Such a matrix is always routed through the splitting path so
    /// <see cref="EmitTablixSliced"/> can tile its columns — even when it fits the page vertically — since a
    /// wide-but-short matrix would otherwise just squeeze its columns thinner instead of tiling.</summary>
    private static bool IsColumnTilingMatrix(Elements.ReportElement el)
        => el is Elements.TablixElement t && t.MinColumnWidth > Unit.Zero && BandRenderer.CanPaginateTablix(t);

    /// <summary>Emits a band taller than a full column by splitting it ELEMENT-BY-ELEMENT across pages/columns:
    /// Breakable flow text continues by line and tables by row. Other elements are placed whole
    /// on the page where they fit. Elements are cut on a clean horizontal
    /// line (top-to-bottom order). A single element taller than a whole column is emitted alone on its own page
    /// so pagination always makes progress and terminates.</summary>
    private void EmitBandSplit(IBand band, Unit bandTarget, MatrixPlans? matrixPlans)
    {
        var remaining = band.Elements
            .Select(element => element.PropertyExpressions.Count == 0 ? element : renderer.ApplyPropertyExpressions(element, ctx) with { PropertyExpressions = default })
            .Where(element => element.Visible)
            .OrderBy(element => element.Bounds.Y.Mils)
            .ToList();
        Unit sliceTop = Unit.Zero; // band-space Y where the current slice begins; maps to the page's current Y
        Unit reached = Unit.Zero;  // band-space Y of the lowest content emitted so far (== contentExtent at the end)

        while (remaining.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (page.RemainingInColumn <= Unit.Zero)
            {
                flow.BreakOrAdvance();
            }
            var available = page.RemainingInColumn;
            var slice = new List<Elements.ReportElement>();
            Unit sliceBottom = sliceTop;
            foreach (var el in remaining)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var elemBottom = renderer.EffectiveElementBottom(el, ctx, matrixPlans);
                // A column-tiling matrix is never placed "whole" — it must go to the lone EmitTablixSliced path so
                // its columns can tile, even when it fits the page vertically.
                if (elemBottom - sliceTop <= available && !IsColumnTilingMatrix(el))
                {
                    slice.Add(el);
                    if (elemBottom > sliceBottom)
                    {
                        sliceBottom = elemBottom;
                    }
                }
                else
                {
                    break; // this element and everything below it spill to the next slice
                }
            }

            if (slice.Count == 0)
            {
                // Nothing fits whole in the room left. A Tablix (matrix or flat) too tall to place whole paginates
                // BY ROW — filling the remaining space and reprinting its header on each continuation page (SSRS /
                // XtraReports) — instead of overflowing. Any OTHER lone element that can't fit overflows alone only
                // at the column top; otherwise we break to a fresh column and retry.
                var lone = remaining[0];
                var emitted = false;
                Unit? textBottom = null;
                if (lone is TextBoxElement box && TextElementRenderer.IsFormatted(box))
                {
                    var block = renderer.PrepareContinuation(box, ctx);
                    textBottom = box.Bounds.Y + block.Bounds.Height;
                    if (textBottom - sliceTop <= page.FullColumnHeight && !page.AtColumnTop)
                    {
                        flow.BreakOrAdvance();
                        continue;
                    }
                    if (!box.CanBreak || !box.CanGrow)
                    {
                        throw new InvalidOperationException($"Formatted text box '{box.Id}' exceeds a full column. Enable CanGrow and CanBreak.");
                    }
                    if (remaining.Skip(1).Any(other => other.Bounds.Y < textBottom &&
                        other.Bounds.X < box.Bounds.X + box.Bounds.Width &&
                        other.Bounds.X + other.Bounds.Width > box.Bounds.X))
                    {
                        throw new InvalidOperationException($"Text box '{box.Id}' cannot continue across overlapping elements.");
                    }
                    EmitTextSlices(band, box, block, sliceTop);
                    emitted = true;
                }
                else if (BandRenderer.CanPaginateTablix(lone))
                {
                    EmitTablixSliced(band, (Elements.TablixElement)lone, matrixPlans);
                    emitted = true;
                }
                else if (page.AtColumnTop)
                {
                    var loneOrigin = new Point(page.Origin.X, page.CurrentY - sliceTop);
                    var elementFragmentHeight = renderer.EffectiveElementBottom(lone, ctx, matrixPlans) - sliceTop;
                    var elementFragment = renderer.RenderElements([lone], loneOrigin, ctx, matrixPlans);
                    EmitContent(renderer.ComposeBand(band, page.Origin, page.ColumnWidth, elementFragmentHeight, ctx, elementFragment), elementFragmentHeight);
                    emitted = true;
                }

                if (emitted)
                {
                    reached = textBottom ?? renderer.EffectiveElementBottom(lone, ctx, matrixPlans);
                    remaining.RemoveAt(0);
                    if (remaining.Count > 0)
                    {
                        sliceTop = remaining[0].Bounds.Y;
                        if (!BandRenderer.CanPaginateTablix(remaining[0]))
                        {
                            flow.BreakOrAdvance();
                        }
                    }
                }
                else
                {
                    flow.BreakOrAdvance(); // out of room → fresh column/page, full height
                }
                continue;
            }

            // Render the slice rebased so sliceTop lands at the page's current Y (top of the new page/column).
            var origin = new Point(page.Origin.X, page.CurrentY - sliceTop);
            var fragmentHeight = sliceBottom - sliceTop;
            var fragment = renderer.RenderElements(slice, origin, ctx, matrixPlans);
            EmitContent(renderer.ComposeBand(band, page.Origin, page.ColumnWidth, fragmentHeight, ctx, fragment), fragmentHeight);
            reached = sliceBottom;

            foreach (var el in slice)
            {
                cancellationToken.ThrowIfCancellationRequested();
                remaining.Remove(el);
            }
            if (remaining.Count > 0)
            {
                sliceTop = remaining[0].Bounds.Y; // next slice starts at the first un-emitted element's top
                // A paginating matrix continues in the REMAINING space of this column (EmitTablixSliced fills it,
                // then breaks itself), so it doesn't waste the rest of the page; everything else breaks now.
                if (!BandRenderer.CanPaginateTablix(remaining[0]))
                {
                    flow.BreakOrAdvance();
                }
            }
        }

        // Preserve the band's declared height: a band whose declared Height exceeds its content (intentional
        // trailing whitespace), or an empty oversized band, must still consume that height — the same total the
        // non-split path would (Measure = Max(band.Height, content)). Flow the trailing whitespace across pages.
        // A shrink-opt-in band has bandTarget == content, so trailing is zero and this is a no-op.
        var trailing = bandTarget - reached;
        while (trailing > Unit.Zero)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var available = page.RemainingInColumn;
            if (available <= Unit.Zero)
            {
                flow.BreakOrAdvance();
                continue;
            }
            if (trailing <= available)
            {
                EmitContent(renderer.ComposeBand(band, page.Origin, page.ColumnWidth, trailing, ctx, []), trailing);
                break;
            }
            EmitContent(renderer.ComposeBand(band, page.Origin, page.ColumnWidth, available, ctx, []), available);
            trailing -= available;
            flow.BreakOrAdvance();
        }
    }

    /// <summary>Paginates a Tablix (matrix OR flat) too big for one page, emitting it one page-tile at a time. A
    /// tall Tablix splits by ROW; a matrix with <see cref="Elements.TablixElement.MinColumnWidth"/> set that is also
    /// too WIDE splits by COLUMN as well — the column tiles of a row-band are emitted first, then the next row-band
    /// (SSRS "Across then Down"), with the headers reprinted on every tile. An indivisible anchor can move once to a fresh column.</summary>
    private void EmitTablixSliced(IBand band, Elements.TablixElement tablix, MatrixPlans? matrixPlans)
    {
        // Smallest worthwhile slice: the header band + one data row. If less than that is left (and we're not
        // already at the column top, where we must emit anyway to make progress), break to a fresh column first so
        // a slice never overflows by a stray header+row. A matrix's header is its column-group levels; a flat
        // table declares its header block.
        int colLevels = tablix.ColumnGroups.Count(g => !string.IsNullOrWhiteSpace(g.GroupExpression));
        int headerRows = colLevels > 0 ? colLevels : Math.Max(0, tablix.HeaderRowCount);
        if (colLevels > 0 && tablix.GetMeasureCells().Count > 1)
        {
            headerRows++;
        }

        int startRow = 0;
        while (true) // row-bands (down the rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int visibleHeaders = startRow == 0 || tablix.RepeatColumnHeaders ? headerRows : 0;
            var minSlice = Unit.FromMm((visibleHeaders + 1) * Internal.TablixRenderer.RowHeightMm);
            if (!tablix.IsMatrix() && tablix.RowHeights.Count > 0)
            {
                double headers = Enumerable.Range(0, visibleHeaders)
                    .Sum(i => Elements.FlatTablixTemplate.HeightMm(tablix, i));
                int detail = headerRows + Math.Max(0, startRow - headerRows) % Math.Max(1, tablix.DetailRowCount);
                minSlice = Unit.FromMm(headers + Elements.FlatTablixTemplate.HeightMm(tablix, detail));
            }
            if (page.RemainingInColumn <= Unit.Zero || (!page.AtColumnTop && page.RemainingInColumn < minSlice))
            {
                flow.BreakOrAdvance();
            }
            // One height for the whole row-band so every column tile of the band spans the SAME rows (they must
            // line up). Captured once, here, then reused for each column tile on its fresh page.
            var bandHeight = page.RemainingInColumn;
            int startCol = 0;
            int nextRowOfBand = -1;
            while (true) // column tiles of this row-band (across the columns)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var origin = new Point(page.Origin.X, page.CurrentY - tablix.Bounds.Y);
                var (prims, height, nextRow, nextCol) =
                    renderer.RenderTablixTile(tablix, origin, ctx, startRow, startCol, bandHeight, page.ColumnWidth, matrixPlans);
                if (height == Unit.Zero && nextRow == startRow)
                {
                    if (page.AtColumnTop)
                    {
                        throw new InvalidOperationException($"Tablix '{tablix.Id}' cannot fit the formatted cell at row {startRow + 1} in a full column.");
                    }
                    nextRowOfBand = startRow;
                    break;
                }
                EmitContent(renderer.ComposeBand(band, page.Origin, page.ColumnWidth, height, ctx, prims), height);
                nextRowOfBand = nextRow;
                if (nextCol < 0)
                {
                    break; // every column of this row-band is drawn
                }
                startCol = nextCol;
                flow.BreakOrAdvance(); // next column tile on a fresh column/page
            }
            if (nextRowOfBand < 0)
            {
                break; // matrix fully drawn (all rows, all columns)
            }
            startRow = nextRowOfBand;
            flow.BreakOrAdvance(); // next row-band on a fresh column/page
        }
    }
}
