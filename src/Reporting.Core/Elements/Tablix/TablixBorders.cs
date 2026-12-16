using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Elements;

/// <summary>Shared edge policy for adjacent table cells in reading order.</summary>
public static class TablixBorders
{
    /// <summary>Fallback used only when neither cell declares a border.</summary>
    public static BorderSide Grid { get; } = new(BorderLineStyle.Solid, Unit.FromPoint(0.5), Color.FromHex("#CBD5E1"));

    /// <summary>Prefer visible explicit lines, then greater width, then the top or left cell.</summary>
    public static BorderSide Resolve(BorderSide? first, BorderSide? second)
    {
        if (first is null && second is null) return Grid;
        if (first is not { IsVisible: true }) return second is { IsVisible: true } ? second : BorderSide.None;
        return second is { IsVisible: true } && second.Thickness > first.Thickness ? second : first;
    }
}
