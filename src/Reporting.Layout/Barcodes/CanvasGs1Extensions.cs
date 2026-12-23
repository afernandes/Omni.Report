using Reporting.Barcode;
using Reporting.Barcode.Gs1;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Styling;

namespace Reporting.Rendering.Fluent;

/// <summary>Draws validated GS1 elements without evaluating report expressions.</summary>
public static class CanvasGs1Extensions
{
    /// <summary>Checks the complete symbol before emitting any ink. Linear symbols default to a caption.</summary>
    public static void Gs1(this CanvasPage page, Gs1Data data, Rectangle bounds, double angle = 0,
        bool? showText = null, DataMatrixOptions? options = null, TextStyle? style = null,
        Gs1DigitalLink? digitalLink = null, QrErrorCorrection correction = QrErrorCorrection.Medium)
    {
        ArgumentNullException.ThrowIfNull(page);
        var result = Gs1Encoder.Encode(data, options, digitalLink, correction);
        if (result.Geometry is not { } symbol)
        {
            throw new InvalidDataException($"{result.ErrorCode}: {result.ErrorMessage}");
        }
        var layout = BarcodeInspector.CreateLayout(result, bounds, angle, result.DigitalLinkUri is null && (showText ?? result.Family == BarcodeFamily.Linear));
        var analysis = BarcodeInspector.Measure(result, layout, 300, angle);
        if (Gs1Encoder.CheckPrint(data, analysis, angle) is { } issue)
        {
            throw new InvalidDataException($"{issue.Code}: {issue.Message}");
        }
        var bars = layout.Project(symbol.NormalizedBars()).ToArray();
        if (bars.Any(bar => bar.Width <= Unit.Zero || bar.Height <= Unit.Zero))
        {
            throw new InvalidDataException("BAR004: The barcode does not fit at the document resolution.");
        }
        style ??= TextStyle.Default;
        var fill = new BrushStyle(style.ForeColor);
        foreach (var bar in bars)
        {
            page.Context.DrawRectangle(bar, null, fill);
        }
        if (layout.Caption is { } strip)
        {
            var caption = layout.CaptionStyle(style);
            string text = data.HumanReadable!;
            page.Text(text, strip, layout.FitCaption(caption, page.MeasureText(text, caption)));
        }
    }
}
