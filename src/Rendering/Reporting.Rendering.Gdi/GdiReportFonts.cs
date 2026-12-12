using System.Drawing;
using System.Runtime.CompilerServices;
using Reporting.Fonts;

namespace Reporting.Rendering.Gdi;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal static class GdiReportFonts
{
    private static readonly ConditionalWeakTable<ReportFontFace, GdiPrivateFace> Faces = new();

    private static readonly ConditionalWeakTable<Font, GdiPrivateFace> Owners = new();

    internal static Font Create(Reporting.Styling.Font font, float? dpi)
    {
        var resolved = ReportFonts.ResolveForRendering(font);
        var size = (float)font.Size * (dpi ?? 72f) / 72f;
        var unit = dpi.HasValue ? GraphicsUnit.Pixel : GraphicsUnit.Point;
        var style = font.Style.ToGdiFontStyle();
        if (resolved?.Face is not { } face)
            return new Font(resolved?.Family ?? font.Family, size, style, unit);

        var asset = Faces.GetValue(face, f => new GdiPrivateFace(f));
        var physical = face.Style.ToGdiFontStyle() | (style & (FontStyle.Underline | FontStyle.Strikeout));
        var result = asset.Create(size, physical, unit);
        Owners.Add(result, asset);
        return result;
    }
}
