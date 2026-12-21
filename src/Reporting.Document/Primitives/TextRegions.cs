using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives;

/// <summary>Resolves physical hit areas and navigation without remeasuring the report.</summary>
public static class TextRegions
{
    /// <summary>Returns the action of the fragment, inheriting the box only when no override was defined.</summary>
    public static InlineNavigation ResolveNavigation(this DrawTextPrimitive text, TextFragment part)
    {
        if (part.NavigationId < 0 || part.NavigationId > text.Navigation.Count)
        {
            return new(null, null, null, true);
        }
        var entry = part.NavigationId == 0 ? null : text.Navigation[part.NavigationId - 1];
        var detail = entry?.OverridesAction == true ? entry.Drillthrough : text.Drillthrough;
        var link = entry?.OverridesAction == true ? entry.LinkTarget : text.LinkTarget;
        if (detail is not null || !ReportLinkPolicy.IsAllowed(link) ||
            link!.StartsWith("?drillthrough=", StringComparison.OrdinalIgnoreCase))
        {
            link = null;
        }
        return new(entry?.BookmarkId, link, detail, entry?.OverridesAction == true);
    }

    /// <summary>Clips a measured fragment to the text box and all enclosing rectangular clips.</summary>
    public static Rectangle? VisibleBounds(this DrawTextPrimitive text, TextFragment part) =>
        text.VisibleBounds() is { } box ? Intersect(box, QuarterTurn.Project(text.Bounds, text.Style.Angle, part.Bounds)) : null;

    /// <summary>Returns the physical box after applying all enclosing rectangular clips.</summary>
    public static Rectangle? VisibleBounds(this DrawTextPrimitive text) => VisibleBounds((LayoutPrimitive)text);

    /// <summary>Returns the physical envelope shared by bookmarks and link annotations.</summary>
    public static Rectangle? VisibleBounds(this LayoutPrimitive text)
    {
        Rectangle? bounds = text.Bounds;
        if (text.ClipBounds is { } outer) bounds = Intersect(text.Bounds, outer);
        foreach (var clip in text.AdditionalClips)
        {
            if (bounds is not { } current) return null;
            bounds = Intersect(current, clip.Bounds);
        }
        return bounds;
    }

    /// <summary>Finds the first visible fragment of a match in reading order.</summary>
    public static Rectangle? MatchBounds(this DrawTextPrimitive text, int start, int length)
    {
        if (text.Lines.Count == 0) return text.VisibleBounds();
        int end = start + length;
        foreach (var line in text.Lines)
        {
            if (line.Start >= end) break;
            if (line.Start + line.Length <= start) continue;
            foreach (var part in line.Fragments)
            {
                if (part.Start < end && part.Start + part.Length > start &&
                    text.VisibleBounds(part) is { } visible)
                {
                    return visible;
                }
            }
        }
        return null;
    }

    private static Rectangle? Intersect(Rectangle bounds, Rectangle clip)
    {
        var left = bounds.X > clip.X ? bounds.X : clip.X;
        var top = bounds.Y > clip.Y ? bounds.Y : clip.Y;
        var right = bounds.Right < clip.Right ? bounds.Right : clip.Right;
        var bottom = bounds.Bottom < clip.Bottom ? bounds.Bottom : clip.Bottom;
        if (right <= left || bottom <= top) return null;
        return new Rectangle(left, top, right - left, bottom - top);
    }

}
