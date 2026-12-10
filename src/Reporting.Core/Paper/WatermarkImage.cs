using Reporting.Common;
using Reporting.Styling;

namespace Reporting.Paper;

/// <summary>An embedded PNG or JPEG. Original size uses 96 image pixels per inch.</summary>
public sealed record WatermarkImage(
    [property: System.Text.Json.Serialization.JsonConverter(typeof(EmbeddedBytesJsonConverter))]
    EquatableArray<byte> Data) : WatermarkPart
{
    /// <summary>Sizing and repetition within the chosen area.</summary>
    public WatermarkImageMode Mode { get; init; } = WatermarkImageMode.Zoom;
    /// <summary>Horizontal anchor, or null for the sizing mode default.</summary>
    public HorizontalAlignment? HorizontalAlignment { get; init; }
    /// <summary>Vertical anchor, or null for the sizing mode default.</summary>
    public VerticalAlignment? VerticalAlignment { get; init; }

    private readonly double _scale = 1;

    /// <summary>Positive multiplier applied after sizing. One preserves the mode's result.</summary>
    public double Scale
    {
        get => _scale;
        init => _scale = double.IsFinite(value) && value > 0 ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Image scale must be positive and finite.");
    }
}
