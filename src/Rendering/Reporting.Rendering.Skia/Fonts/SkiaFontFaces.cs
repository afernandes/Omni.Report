using System.Runtime.CompilerServices;
using Reporting.Fonts;
using Reporting.Styling;
using SkiaSharp;

namespace Reporting.Rendering.Skia;

internal static class SkiaFontFaces
{
    private static readonly ConditionalWeakTable<ReportFontFace, SKTypeface> Cache = new();

    internal static SKTypeface Load(ReadOnlySpan<byte> bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        return SKTypeface.FromData(data) ?? throw new InvalidDataException("Invalid or unsupported OpenType font.");
    }

    internal static FontStyle StyleOf(SKTypeface face) =>
        (face.IsBold ? FontStyle.Bold : FontStyle.Regular) |
        (face.IsItalic ? FontStyle.Italic : FontStyle.Regular);

    internal static SKTypeface Resolve(Font font)
    {
        var resolution = ReportFonts.ResolveForRendering(font);
        if (resolution?.Face is { } face) return Cache.GetValue(face, f => Load(f.Data.Span));
        return SKTypeface.FromFamilyName(resolution?.Family ?? font.Family, font.Style.ToSKFontStyle())
            ?? SKTypeface.Default;
    }
}
