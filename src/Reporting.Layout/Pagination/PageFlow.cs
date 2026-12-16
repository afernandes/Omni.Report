using Reporting.Bands;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Internal;

namespace Reporting.Layout.Pagination;

/// <summary>Coordinates physical pages, columns and repeating headers for exactly one layout pass.</summary>
internal sealed class PageFlow(
    ReportDefinition def,
    PageAccumulator page,
    BandRenderer renderer,
    ReportExpressionContext ctx,
    Func<IBand, IReportExpressionContext, bool> isVisible,
    int pageNumberOffset,
    CancellationToken cancellationToken)
{
    private readonly List<GroupBand> _repeatHeaders = [];

    internal GroupSectionTracker Sections { get; } = new();

    private Unit _sectionTop;

    internal void Initialize()
    {
        var height = def.PageHeader is { } header && isVisible(header, ctx) ? header.Height : Unit.Zero;
        _sectionTop = def.PageSetup.Margins.Top + height;
        SetContentBottom();
    }

    internal void StartSection()
    {
        if (page.CurrentY > _sectionTop) BreakPage();
    }

    internal void RegisterHeader(GroupBand group)
    {
        if (group.RepeatHeaderOnNewPage) _repeatHeaders.Add(group);
    }

    internal void UnregisterHeader(GroupBand group) => _repeatHeaders.Remove(group);

    internal void EnsureGroupRoom(Unit height)
    {
        var repeatedHeight = Unit.Zero;
        foreach (var ancestor in _repeatHeaders)
        {
            using var scope = ctx.UseGroup(ancestor.Name);
            if (ancestor.Header is not null) repeatedHeight += renderer.Measure(ancestor.Header, ctx);
        }
        // Oversized groups must flow normally, even when they cannot fit in a fresh column.
        if (height <= page.FullColumnHeight - repeatedHeight) EnsureRoom(height);
    }

    internal Unit ReserveLabel(Unit height, Unit spacing)
    {
        var gap = page.PreviousWasLabel ? spacing : Unit.Zero;
        if ((long)gap.Mils + height.Mils > page.RemainingInColumn.Mils)
        {
            if (page.FullColumnHeight < height || !page.AdvanceColumn()) BreakPage();
            gap = Unit.Zero;
        }
        if (!page.Fits(height))
        {
            throw new InvalidOperationException("The label height exceeds the space available below the page headers.");
        }
        return gap;
    }

    /// <summary>Snake to the next column if one is available, otherwise break to a new page.</summary>
    internal void BreakOrAdvance()
    {
        cancellationToken.ThrowIfCancellationRequested();
        // A one-off report header can consume the entire first page. Its remaining columns share
        // the same unusable top, so skip them and try a new physical page before rejecting the layout.
        if (page.FullColumnHeight <= Unit.Zero || !page.AdvanceColumn())
        {
            BreakPage();
        }
        if (page.RemainingInColumn <= Unit.Zero)
        {
            throw new InvalidOperationException(
                "Não há área útil para continuar a banda após a quebra de página. Verifique os cabeçalhos repetidos e o rodapé.");
        }
    }

    internal void EnsureRoom(Unit needed)
    {
        if (page.Fits(needed))
        {
            return;
        }
        // Multi-column (snake): move to the next column on the same physical page before breaking it.
        if (page.AdvanceColumn())
        {
            return;
        }
        BreakPage();
    }

    internal void BreakPage()
    {
        EmitPageFooter();
        page.Flush();
        ctx.ResetPage();
        ctx.PageNumber = page.PageNumber + pageNumberOffset;
        SetContentBottom();
        EmitPageHeader();
        // Reprint the headers of groups that span this break (RepeatHeaderOnNewPage), below the page header, so a
        // continuation page still shows which group(s) the rows belong to. Outer→inner (registration order).
        for (int depth = 0; depth < def.Groups.Count; depth++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var group = def.Groups[depth];
            if (group.Header is null || !_repeatHeaders.Contains(group))
            {
                continue;
            }
            using var selection = ctx.UseGroup(depth);
            if (!isVisible(group, ctx) || !isVisible(group.Header, ctx)) continue;
            var layout = renderer.Render(group.Header, page.Origin, ctx, width: page.ColumnWidth);
            page.Emit(Sections.Header(layout.Primitives, depth, continuation: true), layout.Height);
        }
        page.MarkColumnTop(); // snake columns on the new page begin below its page header
    }

    private void SetContentBottom()
    {
        var setup = def.PageSetup;
        var footerHeight = def.PageFooter is { } footer && isVisible(footer, ctx) ? footer.Height : Unit.Zero;
        page.ContentBottom = setup.IsContinuous ? new Unit(int.MaxValue / 2) : setup.PageHeight - setup.Margins.Bottom - footerHeight;
    }

    internal void EmitPageHeader()
    {
        if (def.PageHeader is null || !isVisible(def.PageHeader, ctx))
        {
            return;
        }
        // First-page suppression: known up front (page 1 is page 1 on both passes).
        if (page.PageNumber == 1 && !def.PageHeader.PrintOnFirstPage)
        {
            return;
        }
        // Last-page suppression: needs the total page count, which is only known on the second pass
        // (ctx.TotalPages > 0). Suppressing the last page's header never changes the count — the content
        // that fit on the last page WITH the header still fits without it, and nothing flows in after it.
        if (ctx.TotalPages > 0 && page.PageNumber == ctx.TotalPages && !def.PageHeader.PrintOnLastPage)
        {
            return;
        }
        var layout = renderer.Render(def.PageHeader, page.Origin, ctx, width: def.PageSetup.ContentWidth);
        page.Emit(layout.Primitives, layout.Height);
    }

    internal void EmitPageFooter()
    {
        if (def.PageFooter is null || !isVisible(def.PageFooter, ctx))
        {
            return;
        }
        // First-page / last-page suppression. The footer is bottom-anchored (EmitFixed below does NOT consume
        // content Y), so suppressing it never reflows content — page count is unaffected on either page.
        // Last-page gating needs the total, known only on the second pass (ctx.TotalPages > 0).
        if (page.PageNumber == 1 && !def.PageFooter.PrintOnFirstPage)
        {
            return;
        }
        if (ctx.TotalPages > 0 && page.PageNumber == ctx.TotalPages && !def.PageFooter.PrintOnLastPage)
        {
            return;
        }
        // PageFooter is anchored at the bottom of the page: origin Y = (pageHeight - margin.Bottom - footer.Height).
        if (def.PageSetup.IsContinuous)
        {
            // No bottom anchor for continuous paper — emit inline at current Y.
            var layout = renderer.Render(def.PageFooter, page.Origin, ctx, width: def.PageSetup.ContentWidth);
            page.Emit(layout.Primitives, layout.Height);
            return;
        }
        var footerY = def.PageSetup.PageHeight - def.PageSetup.Margins.Bottom - def.PageFooter.Height;
        var origin = new Point(def.PageSetup.Margins.Left, footerY);
        var fixedLayout = renderer.Render(def.PageFooter, origin, ctx, width: def.PageSetup.ContentWidth);
        page.EmitFixed(fixedLayout.Primitives);
    }
}
