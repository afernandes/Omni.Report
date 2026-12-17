using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

public partial class RichTextPreview
{
    [Parameter, EditorRequired] public ElementViewModel Item { get; set; } = default!;
    private RichParagraph[] _blocks = [];
    private Font _font = Font.Default;

    protected override void OnParametersSet()
    {
        var box = (TextBoxElement)Item.ToElement();
        _font = box.Style.Font ?? Font.Default;
        _blocks = new RichTextDraft(box).Blocks;
    }

    private static string Layout(RichParagraph p) => FormattableString.Invariant(
        $"text-align:{p.Align ?? "inherit"};text-indent:{p.Indent}mm;padding:{p.Before}mm 0 {p.After}mm;line-height:calc(1.2em + {p.Spacing}mm);");

    private string Appearance(RichStyle style)
    {
        var flags = ((style.Flags ?? (int)_font.Style) | style.Added) & ~style.Removed;
        var weight = (flags & 1) != 0 ? "bold" : "normal";
        var italic = (flags & 2) != 0 ? "italic" : "normal";
        var decoration = ((flags & 4) != 0 ? "underline " : "") + ((flags & 8) != 0 ? "line-through" : "");
        var family = style.Family is null ? "inherit" : "'" + string.Concat(style.Family.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-')) + "'";
        var color = style.Fg is null ? "inherit" : ColorCssConverter.Css(Color.FromHex(style.Fg).Resolve());
        var fill = style.Bg is null ? "transparent" : ColorCssConverter.Css(Color.FromHex(style.Bg).Resolve());
        var size = (style.Size ?? _font.Size) / Math.Max(1, _font.Size);
        return FormattableString.Invariant($"font-family:{family};font-size:{size}em;color:{color};background:{fill};font-weight:{weight};font-style:{italic};text-decoration:{decoration};");
    }
}
