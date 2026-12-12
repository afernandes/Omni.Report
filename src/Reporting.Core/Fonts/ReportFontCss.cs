using System.Globalization;
using System.Text;
using Reporting.Styling;

namespace Reporting.Fonts;

/// <summary>Generates CSS for fonts explicitly licensed for web distribution by the host.</summary>
public static class ReportFontCss
{
    /// <summary>Quotes a family name as a single CSS string safe for SVG and HTML style nodes.</summary>
    public static string Quote(string family)
    {
        var result = new StringBuilder("'");
        foreach (var rune in family.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune) || rune.Value is ' ' or '-' or '_')
                result.Append(rune);
            else
                result.Append('\\').Append(rune.Value.ToString("x", CultureInfo.InvariantCulture)).Append(' ');
        }
        return result.Append("'").ToString();
    }

    /// <summary>Returns an empty rule for server-only faces.</summary>
    public static string Rule(ReportFontFace face)
    {
        if (!face.AllowWebEmbedding) return string.Empty;
        var weight = face.Style.HasFlag(FontStyle.Bold) ? 700 : 400;
        var slant = face.Style.HasFlag(FontStyle.Italic) ? "italic" : "normal";
        var mime = face.Data.Span.StartsWith("OTTO"u8) ? "otf" : "ttf";
        return $"@font-face{{font-family:{Quote(face.Family)};font-weight:{weight};font-style:{slant};" +
            $"src:url(data:font/{mime};base64,{Convert.ToBase64String(face.Data.Span)})}}";
    }
}
