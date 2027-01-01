using Reporting.Common;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;

namespace Reporting.Layout.Internal;

/// <summary>Freezes colors before a page can be streamed, cached or exported outside its generation scope.</summary>
internal static class PageColors
{
    internal static PhysicalPageSetup Freeze(PhysicalPageSetup setup)
    {
        if (setup.Form is { } form)
        {
            form.Validate(setup);
            if (form.Destinations == PageFormDestination.DesignOnly)
                setup = setup with { Form = null };
        }

        if (setup.Watermark is { Text: { Color.SemanticKey: not null } text } watermark)
            setup = setup with { Watermark = watermark with { Text = text with { Color = text.Color.Resolve() } } };

        return setup;
    }

    internal static RenderedPage Create(int number, PhysicalPageSetup setup, LayoutPrimitive[] items)
    {
        setup = Freeze(setup);
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = items[i] switch
            {
                DrawTextPrimitive t when t.Style.ForeColor.SemanticKey is not null =>
                    t with { Style = t.Style with { ForeColor = t.Style.ForeColor.Resolve() } },
                DrawLinePrimitive l when l.Pen.Color.SemanticKey is not null => l with { Pen = Resolve(l.Pen)! },
                DrawRectanglePrimitive p when NeedsResolution(p.Pen, p.Fill) =>
                    p with { Pen = Resolve(p.Pen), Fill = Resolve(p.Fill) },
                DrawEllipsePrimitive p when NeedsResolution(p.Pen, p.Fill) =>
                    p with { Pen = Resolve(p.Pen), Fill = Resolve(p.Fill) },
                DrawPolygonPrimitive p when NeedsResolution(p.Pen, p.Fill) =>
                    p with { Pen = Resolve(p.Pen), Fill = Resolve(p.Fill) },
                DrawPathPrimitive p when NeedsResolution(p.Pen, p.Fill) =>
                    p with { Pen = Resolve(p.Pen), Fill = Resolve(p.Fill) },
                var item => item
            };
        }
        return new RenderedPage(number, setup, new EquatableArray<LayoutPrimitive>(items));
    }

    private static bool NeedsResolution(PenStyle? pen, BrushStyle? fill) =>
        pen?.Color.SemanticKey is not null || fill?.Color.SemanticKey is not null ||
        fill?.GradientEndColor?.SemanticKey is not null;

    private static PenStyle? Resolve(PenStyle? pen) =>
        pen?.Color.SemanticKey is null ? pen : pen with { Color = pen.Color.Resolve() };

    private static BrushStyle? Resolve(BrushStyle? fill) => fill is null ? null : fill with
    {
        Color = fill.Color.Resolve(),
        GradientEndColor = fill.GradientEndColor?.Resolve()
    };
}
