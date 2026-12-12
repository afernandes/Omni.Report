using Reporting.Styling;

namespace Reporting.Fonts;

/// <summary>A trusted, application-supplied font. Web distribution requires explicit permission.</summary>
public sealed class ReportFontFace
{
    /// <summary>Copies a validated font from a trusted application source.</summary>
    public ReportFontFace(string family, FontStyle style, ReadOnlyMemory<byte> bytes, bool allowWebEmbedding)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        if (bytes.IsEmpty) throw new ArgumentException("Font data is empty.", nameof(bytes));
        Family = family;
        Style = style & (FontStyle.Bold | FontStyle.Italic);
        Data = bytes.ToArray();
        AllowWebEmbedding = allowWebEmbedding;
    }

    /// <summary>Internal family name.</summary>
    public string Family { get; }
    /// <summary>Weight and slant of this face.</summary>
    public FontStyle Style { get; }
    /// <summary>OpenType file content.</summary>
    public ReadOnlyMemory<byte> Data { get; }
    /// <summary>Whether the host permits distributing the full font to browsers.</summary>
    public bool AllowWebEmbedding { get; }
}
