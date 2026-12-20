namespace Reporting.Styling;

/// <summary>Independent font attributes in a style declaration.</summary>
[Flags]
public enum FontParts
{
    /// <summary>No members.</summary>
    None = 0,
    /// <summary>Bold.</summary>
    Bold = (int)FontStyle.Bold,
    /// <summary>Italic.</summary>
    Italic = (int)FontStyle.Italic,
    /// <summary>Underline.</summary>
    Underline = (int)FontStyle.Underline,
    /// <summary>Strikeout.</summary>
    Strikeout = (int)FontStyle.Strikeout,
    /// <summary>Family.</summary>
    Family = 1 << 4,
    /// <summary>Size.</summary>
    Size = 1 << 5,
    /// <summary>Every member.</summary>
    All = Bold | Italic | Underline | Strikeout | Family | Size
}
