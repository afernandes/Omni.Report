using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Elements;

internal sealed partial class ElementAppearance
{
    private Font DisplayFont => Declaration.Font ?? Font.Default;
    internal bool IsFontInherited => Declaration.Font is null;

    public bool IsBold
    {
        get => DisplayFont.Style.HasFlag(FontStyle.Bold);
        set => Declaration = Declaration.WithFontStyle(FontStyle.Bold, value);
    }

    public bool IsItalic
    {
        get => DisplayFont.Style.HasFlag(FontStyle.Italic);
        set => Declaration = Declaration.WithFontStyle(FontStyle.Italic, value);
    }

    public bool IsUnderline
    {
        get => DisplayFont.Style.HasFlag(FontStyle.Underline);
        set => Declaration = Declaration.WithFontStyle(FontStyle.Underline, value);
    }

    public bool IsStrikethrough
    {
        get => DisplayFont.Style.HasFlag(FontStyle.Strikeout);
        set => Declaration = Declaration.WithFontStyle(FontStyle.Strikeout, value);
    }

    public string FontFamily
    {
        get => DisplayFont.Family;
        set => Declaration = Declaration.WithFont(DisplayFont with { Family = value }, FontParts.Family);
    }

    public double FontSize
    {
        get => DisplayFont.Size;
        set => Declaration = Declaration.WithFont(DisplayFont.WithSize(value), FontParts.Size);
    }

    public HorizontalAlignment HorizontalAlignment
    {
        get => Declaration.HorizontalAlignment;
        set => Declaration = Declaration with { HorizontalAlignment = value };
    }

    public VerticalAlignment VerticalAlignment
    {
        get => Declaration.VerticalAlignment;
        set => Declaration = Declaration with { VerticalAlignment = value };
    }

    public bool WordWrap
    {
        get => Declaration.WordWrap;
        set => Declaration = Declaration with { WordWrap = value };
    }

    public string? Format
    {
        get => Declaration.Format;
        set => Declaration = Declaration with { Format = value };
    }
}
