namespace Reporting.Styling;

/// <summary>Independent properties to restore to their defaults in a style declaration.</summary>
[Flags]
public enum StyleReset
{
    /// <summary>No members.</summary>
    None = 0,
    /// <summary>Font.</summary>
    Font = 1 << 0,
    /// <summary>ForeColor.</summary>
    ForeColor = 1 << 1,
    /// <summary>BackgroundColor.</summary>
    BackgroundColor = 1 << 2,
    /// <summary>BackgroundImage.</summary>
    BackgroundImage = 1 << 3,
    /// <summary>Border.</summary>
    Border = 1 << 4,
    /// <summary>Padding.</summary>
    Padding = 1 << 5,
    /// <summary>Format.</summary>
    Format = 1 << 6,
    /// <summary>Horizontal alignment.</summary>
    HorizontalAlignment = 1 << 7,
    /// <summary>Vertical alignment.</summary>
    VerticalAlignment = 1 << 8,
    /// <summary>Text wrapping.</summary>
    WordWrap = 1 << 9,
    /// <summary>Every member.</summary>
    All = Font | ForeColor | BackgroundColor | BackgroundImage | Border | Padding | Format | HorizontalAlignment | VerticalAlignment | WordWrap
}
