using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Layout.Primitives;

namespace Reporting.Layout.Internal;

internal sealed class ElementNavigation(TextElementRenderer text, TemplateRenderer templates)
{
    internal void Apply(ReportElement element, IReportExpressionContext ctx,
        List<LayoutPrimitive> primitives, int linkFrom, int linkTo)
    {
        // Propagate the element's Action/Bookmark onto every primitive it just emitted, so
        // interactivity-aware exporters (HTML) can wrap them in clickable links / anchors.
        var linkTarget = ResolveLink(element, ctx);
        // A document-map label is literal text (it may carry {expr} placeholders) — render
        // it through the template engine only when it has any, never as a bare expression.
        var docMapLabel = string.IsNullOrWhiteSpace(element.DocumentMapLabel) ? null
            : TemplateRenderer.HasPlaceholders(element.DocumentMapLabel) ? templates.Render(element.DocumentMapLabel, ctx)
            : element.DocumentMapLabel;
        // Bookmark wins as the anchor; a document-map entry without an explicit bookmark still
        // needs one to link to, so synthesise "dm-<id>".
        var bookmarkId = !string.IsNullOrWhiteSpace(element.Bookmark) ? "bm-" + element.Bookmark
            : docMapLabel is not null ? "dm-" + element.Id
            : null;
        if (linkTarget is not null || bookmarkId is not null || docMapLabel is not null)
        {
            // Scope to THIS element's own primitives — a container rect's children (appended after
            // linkTo during recursion) keep their own link/bookmark and never inherit the parent's.
            int linkEnd = linkTo < 0 ? primitives.Count : linkTo;
            var detail = element is TextElement { Action: { Kind: ActionKind.DrillthroughReport } action }
                && !string.IsNullOrWhiteSpace(action.DrillthroughReportName)
                ? text.ResolveDetail(action, action.DrillthroughReportName, ctx)
                : null;
            for (int li = linkFrom; li < linkEnd; li++)
            {
                var primitive = primitives[li];
                if (detail is not null && primitive is DrawTextPrimitive caption)
                {
                    primitive = caption with { Drillthrough = detail };
                }
                primitives[li] = primitive with
                {
                    LinkTarget = linkTarget ?? primitives[li].LinkTarget,
                    BookmarkId = bookmarkId ?? primitives[li].BookmarkId,
                    DocMapLabel = docMapLabel ?? primitives[li].DocMapLabel,
                };
            }
        }
    }

    /// <summary>Resolves the element's <c>Action</c> to a navigation target string: a hyperlink URL
    /// (its expression is evaluated in <paramref name="ctx"/>), <c>"#bm-&lt;id&gt;"</c> for a bookmark
    /// link, or a <c>?drillthrough=</c> query the host resolves. Null when there's no action.</summary>
    private string? ResolveLink(ReportElement element, IReportExpressionContext ctx)
    {
        if (element.Action is not { } a)
        {
            return null;
        }
        return a.Kind switch
        {
            ActionKind.Hyperlink when !string.IsNullOrWhiteSpace(a.Hyperlink) => text.ResolveText(a.Hyperlink, ctx),
            ActionKind.BookmarkLink when !string.IsNullOrWhiteSpace(a.BookmarkId) => "#bm-" + a.BookmarkId,
            ActionKind.DrillthroughReport when !string.IsNullOrWhiteSpace(a.DrillthroughReportName)
                => "?drillthrough=" + Uri.EscapeDataString(a.DrillthroughReportName!),
            _ => null,
        };
    }
}
