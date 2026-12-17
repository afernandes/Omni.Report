using Reporting.Elements;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using SkiaSharp;

namespace Reporting.Output.Pdf;

internal sealed class PdfNavigation
{
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
    private readonly HashSet<string> _written = new(StringComparer.Ordinal);

    internal PdfNavigation(RenderedReport report)
    {
        foreach (var section in report.GetSections())
        {
            if (section.BookmarkId is { } id) _names.TryAdd(id, $"dest{_names.Count}");
        }
    }

    internal void Annotate(SKCanvas canvas, RenderedPage page)
    {
        foreach (var primitive in page.Primitives)
        {
            Mark(canvas, primitive.BookmarkId, primitive.Bounds);
            if (primitive is not DrawTextPrimitive text) continue;
            if (text.Lines.Count == 0)
            {
                Link(canvas, text.LinkTarget, text.Bounds);
                continue;
            }
            if (text.Navigation.Count == 0 && text.LinkTarget is null) continue;
            foreach (var line in text.Lines)
            {
                foreach (var part in line.Fragments)
                {
                    if (text.VisibleBounds(part) is not { } area) continue;
                    var target = text.ResolveNavigation(part);
                    Mark(canvas, target.BookmarkId, area);
                    if (!text.Text.AsSpan(part.Start, part.Length).IsWhiteSpace()) Link(canvas, target.LinkTarget, area);
                }
            }
        }
    }

    private void Mark(SKCanvas canvas, string? id, Reporting.Geometry.Rectangle area)
    {
        if (id is not null && _names.TryGetValue(id, out var name) && _written.Add(id))
        {
            canvas.DrawNamedDestinationAnnotation(new SKPoint((float)area.X.ToPoints(), (float)area.Y.ToPoints()), name);
        }
    }

    private void Link(SKCanvas canvas, string? link, Reporting.Geometry.Rectangle area)
    {
        if (link is null || !ReportLinkPolicy.IsAllowed(link)) return;
        var rect = new SKRect((float)area.X.ToPoints(), (float)area.Y.ToPoints(),
            (float)area.Right.ToPoints(), (float)area.Bottom.ToPoints());
        if (link.StartsWith('#'))
        {
            if (_names.TryGetValue(link[1..], out var name)) canvas.DrawLinkDestinationAnnotation(rect, name);
        }
        else if (Uri.TryCreate(link, UriKind.Absolute, out var uri) && !uri.IsFile)
        {
            canvas.DrawUrlAnnotation(rect, uri.AbsoluteUri);
        }
    }
}
