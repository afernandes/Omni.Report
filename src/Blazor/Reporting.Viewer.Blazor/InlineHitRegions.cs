using Reporting.Elements;
using Reporting.Layout.Primitives;

namespace Reporting.Viewer.Blazor;

internal static class InlineHitRegions
{
    internal static IEnumerable<DrawTextPrimitive> Create(DrawTextPrimitive block)
    {
        if (block.Navigation.Count == 0 && (block.Drillthrough is not null || block.Lines.Count == 0))
        {
            bool linkAllowed = ReportLinkPolicy.IsAllowed(block.LinkTarget) &&
                !block.LinkTarget!.StartsWith("?drillthrough=", StringComparison.OrdinalIgnoreCase);
            if ((block.Drillthrough is not null || linkAllowed) &&
                block.VisibleBounds() is { } bounds)
            {
                yield return block with { Bounds = bounds };
            }
            yield break;
        }
        if (block.Navigation.Count == 0 && block.LinkTarget is null) yield break;
        foreach (var line in block.Lines)
        {
            foreach (var part in line.Fragments)
            {
                if (part.NavigationId < 0 || part.NavigationId > block.Navigation.Count ||
                    part.Start < 0 || part.Length <= 0 || part.Start > block.Text.Length - part.Length)
                {
                    continue;
                }
                var target = block.ResolveNavigation(part);
                if (target.Drillthrough is null && target.LinkTarget is null) continue;
                if (block.Text.AsSpan(part.Start, part.Length).IsWhiteSpace() ||
                    block.VisibleBounds(part) is not { } bounds)
                {
                    continue;
                }
                yield return block with
                {
                    Text = block.Text.Substring(part.Start, part.Length),
                    Bounds = bounds,
                    LinkTarget = target.LinkTarget,
                    Drillthrough = target.Drillthrough,
                    Lines = default,
                    Navigation = default
                };
            }
        }
    }
}
