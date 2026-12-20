using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Reporting.Styling;
using static System.FormattableString;

namespace Reporting.Designer.Blazor.Components;

public partial class RuleSample : ComponentBase
{
    [Parameter, EditorRequired] public Style Value { get; set; } = Style.Default;

    private static string Edge(BorderSide side)
    {
        if (!side.IsVisible) return "none";
        string line = side.Style switch
        {
            BorderLineStyle.Dashed or BorderLineStyle.DashDot => "dashed",
            BorderLineStyle.Dotted => "dotted",
            BorderLineStyle.Double => "double",
            _ => "solid"
        };
        return Invariant($"{side.Thickness.ToPoints()}pt {line} {ColorCssConverter.Css(side.Color.Resolve())}");
    }

    private string Appearance
    {
        get
        {
            var font = Value.Font ?? Font.Default;
            var family = new string(font.Family.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-').ToArray());
            var border = Value.Border ?? Border.None;
            string fill = ColorCssConverter.Fill(Value.BackgroundColor?.Resolve() ?? Color.White, Value.BackgroundGradientEndColor?.Resolve(),
                Value.BackgroundGradient, Value.BackgroundGradientAngle);
            return Invariant($"font-family:'{family}';font-size:{font.Size}pt;") +
                $"font-weight:{(font.Style.HasFlag(FontStyle.Bold) ? 700 : 400)};" +
                $"font-style:{(font.Style.HasFlag(FontStyle.Italic) ? "italic" : "normal")};" +
                $"text-decoration:{(font.Style.HasFlag(FontStyle.Underline) ? "underline" : "")} {(font.Style.HasFlag(FontStyle.Strikeout) ? "line-through" : "")};" +
                $"color:{ColorCssConverter.Css(Value.ForeColor?.Resolve() ?? Color.Black)};background:{fill};" +
                $"border-top:{Edge(border.Top)};border-bottom:{Edge(border.Bottom)};border-left:{Edge(border.Left)};border-right:{Edge(border.Right)}";
        }
    }
}
