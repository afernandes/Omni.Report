using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting.Colors;

internal static class ColorCssConverter
{
    internal static string Css(Color? value) => value is not { } c ? "transparent"
        : c.A == 255 ? c.ToHex() : $"#{c.R:X2}{c.G:X2}{c.B:X2}{c.A:X2}";

    internal static string Fill(Color? start, Color? end, BackgroundGradientType direction, int angle = 0)
    {
        if (start is null || end is null || direction == BackgroundGradientType.None) return Css(start);
        var axis = $"linear-gradient({angle % 360 + 90}deg";
        if (direction == BackgroundGradientType.Reflected)
            return $"{axis},{Css(start)},{Css(end)} 50%,{Css(start)})";
        if (direction == BackgroundGradientType.Split)
            return $"{axis},{Css(start)} 50%,{Css(end)} 50%)";
        var gradient = direction switch
        {
            BackgroundGradientType.Angled => axis,
            BackgroundGradientType.Center => "radial-gradient(ellipse",
            BackgroundGradientType.TopBottom => "linear-gradient(to bottom",
            BackgroundGradientType.DiagonalLeft => "linear-gradient(to bottom right",
            BackgroundGradientType.DiagonalRight => "linear-gradient(to bottom left",
            _ => "linear-gradient(to right"
        };
        return $"{gradient},{Css(start)},{Css(end)})";
    }

    internal static Color? Parse(string? hex)
    {
        if (string.IsNullOrEmpty(hex) || hex[0] is not ('#' or '@')) return null;
        try { return Color.FromHex(hex); }
        catch (FormatException) { return null; }
    }
}
