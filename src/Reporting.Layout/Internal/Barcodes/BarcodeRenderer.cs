using Reporting.Barcode;
using Reporting.Barcode.Gs1;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

/// <summary>
/// Vector renderer for <see cref="BarcodeElement"/>: takes the element bounds, runs the
/// encoder, and emits one <see cref="DrawRectanglePrimitive"/> per bar/module. The output
/// is pure vectors — PDFs scale lossless and even thermal printers receive
/// resolution-independent geometry.
/// </summary>
internal static class BarcodeRenderer
{
    public static IEnumerable<LayoutPrimitive> Render(
        BarcodeElement element,
        Rectangle bounds,
        string value,
        Color foreColor,
        Reporting.Rendering.TextStyle? textStrip,
        out PaginationDiagnostic? diagnostic, Gs1Data? data, ITextMeasurer measurer, Gs1DigitalLink? digitalLink)
    {
        diagnostic = null;
        var result = data is null ? BarcodeInspector.EncodeAt(element, value, bounds) : BarcodeInspector.EncodeGs1(element, data, digitalLink);
        if (result.Geometry is not { } geometry)
        {
            diagnostic = new(result.ErrorCode!, element.Id, result.ErrorMessage!);
            return [];
        }

        bool caption = textStrip is not null && BarcodeInspector.HasCaption(element, result);
        var layout = BarcodeInspector.CreateLayout(result, bounds, element.Angle, caption);
        if (data is not null)
        {
            if (layout.SymbolBounds.Width <= Unit.Zero || layout.SymbolBounds.Height <= Unit.Zero)
            {
                diagnostic = new("BAR004", element.Id, "The barcode does not fit at the document resolution.");
                return [];
            }
            var analysis = BarcodeInspector.Measure(result, layout, 300, element.Angle);
            if (Gs1Encoder.CheckPrint(data, analysis, element.Angle) is { } issue)
            {
                diagnostic = new(issue.Code, element.Id, issue.Message);
                return [];
            }
        }
        var list = new List<LayoutPrimitive>(geometry.Bars.Count + 1);
        var fill = new BrushStyle(foreColor);
        foreach (var rect in layout.Project(geometry.NormalizedBars()))
        {
            if (rect.Width <= Unit.Zero || rect.Height <= Unit.Zero)
            {
                diagnostic = new("BAR004", element.Id, "The barcode does not fit at the document resolution.");
                return [];
            }
            list.Add(new DrawRectanglePrimitive { Bounds = rect, SourceElementId = element.Id, Fill = fill, Pen = null });
        }
        if (layout.Caption is { } strip && textStrip is not null)
        {
            var captionStyle = layout.CaptionStyle(textStrip);
            if (result.Family == BarcodeFamily.Stacked) value = BarcodeInspector.CaptionText(value);
            if (data is not null || result.Family == BarcodeFamily.Stacked)
            {
                captionStyle = layout.FitCaption(captionStyle, measurer.Measure(value, captionStyle));
            }
            list.Add(new DrawTextPrimitive
            {
                Text = value + geometry.Checksum,
                Bounds = strip,
                Style = captionStyle,
                SourceElementId = element.Id
            });
        }
        return list;
    }
}
