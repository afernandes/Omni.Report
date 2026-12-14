using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Elements.Text;

/// <summary>Text presentation shared by styled elements, independent of the content editor.</summary>
internal sealed class ElementTypography : Notifying
{
    internal bool IsFontInherited => _fontInherited;
    private bool _fontInherited;

    private bool _isBold;
    public bool IsBold { get => _isBold; set => SetFont(ref _isBold, value); }

    private bool _isItalic;
    public bool IsItalic { get => _isItalic; set => SetFont(ref _isItalic, value); }

    private bool _isUnderline;
    public bool IsUnderline { get => _isUnderline; set => SetFont(ref _isUnderline, value); }

    private bool _isStrikethrough;
    public bool IsStrikethrough { get => _isStrikethrough; set => SetFont(ref _isStrikethrough, value); }

    private string _fontFamily = "Arial";
    public string FontFamily { get => _fontFamily; set => SetFont(ref _fontFamily, value); }

    private double _fontSize = 10;
    public double FontSize { get => _fontSize; set => SetFont(ref _fontSize, value); }

    private HorizontalAlignment _horizontalAlignment = HorizontalAlignment.Left;
    public HorizontalAlignment HorizontalAlignment { get => _horizontalAlignment; set => Set(ref _horizontalAlignment, value); }

    private VerticalAlignment _verticalAlignment = VerticalAlignment.Top;
    public VerticalAlignment VerticalAlignment { get => _verticalAlignment; set => Set(ref _verticalAlignment, value); }

    private bool _wordWrap = true;
    public bool WordWrap { get => _wordWrap; set => Set(ref _wordWrap, value); }

    private string? _format;
    public string? Format { get => _format; set => Set(ref _format, value); }

    private void SetFont<T>(ref T field, T value)
    {
        if (Set(ref field, value)) _fontInherited = false;
    }

    public Font? BuildFont()
    {
        if (_fontInherited) return null;

        var fontStyle = FontStyle.Regular;
        if (IsBold) fontStyle |= FontStyle.Bold;
        if (IsItalic) fontStyle |= FontStyle.Italic;
        if (IsUnderline) fontStyle |= FontStyle.Underline;
        if (IsStrikethrough) fontStyle |= FontStyle.Strikeout;
        return new Font(FontFamily, FontSize, fontStyle);
    }

    public void LoadFrom(Style style)
    {
        var fontStyle = style.Font?.Style ?? FontStyle.Regular;
        FontFamily = style.Font?.Family ?? "Arial";
        FontSize = style.Font?.Size ?? 10;
        IsBold = (fontStyle & FontStyle.Bold) != 0;
        IsItalic = (fontStyle & FontStyle.Italic) != 0;
        IsUnderline = (fontStyle & FontStyle.Underline) != 0;
        IsStrikethrough = (fontStyle & FontStyle.Strikeout) != 0;
        HorizontalAlignment = style.HorizontalAlignment;
        VerticalAlignment = style.VerticalAlignment;
        WordWrap = style.WordWrap;
        Format = style.Format;
        // The editor displays Arial 10 for an inherited font. Keep that fallback out of the model.
        _fontInherited = style.Font is null;
    }
}
