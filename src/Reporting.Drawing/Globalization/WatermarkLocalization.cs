using Reporting.Paper;

namespace Reporting.Globalization;

/// <summary>Resolves the text decoration of a physical page before recording its drawing commands.</summary>
public static class WatermarkLocalization
{
    /// <summary>Preserves the image, layer, rotation and typography of the original page.</summary>
    public static PageWatermark Localize(this PageWatermark watermark, ReportMessages messages,
        string key = "Page.Watermark.Text")
    {
        ArgumentNullException.ThrowIfNull(watermark);
        ArgumentNullException.ThrowIfNull(messages);
        return watermark.Text is not { } text ? watermark : watermark with
        {
            Text = text with { Value = messages.Text(key, text.Value) }
        };
    }
}
