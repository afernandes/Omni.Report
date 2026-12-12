using System.Collections.Concurrent;
using Reporting.Fonts;
using Reporting.Styling;
using SkiaSharp;

namespace Reporting.Rendering.Skia;

internal sealed class SkiaReportFontResolver : IReportFontResolver
{
    private static readonly ConcurrentDictionary<(string Family, FontStyle Style), ReportFontResolution> SystemFaces = new();
    private readonly Dictionary<string, ReportFontFace[]> _private;
    private readonly string? _fallback;
    private static readonly Lazy<HashSet<string>> Installed = new(() =>
        new HashSet<string>(SKFontManager.Default.FontFamilies, StringComparer.OrdinalIgnoreCase));

    internal SkiaReportFontResolver(ReportFontFace[] faces, string? fallback, bool strict)
    {
        Faces = Array.AsReadOnly(faces);
        Strict = strict;
        _private = faces.GroupBy(f => f.Family, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);
        if (fallback is not null && !IsAvailable(fallback))
            throw new ArgumentException($"Fallback font '{fallback}' is unavailable.", nameof(fallback));
        _fallback = fallback;
    }

    public IReadOnlyList<ReportFontFace> Faces { get; }
    public bool Strict { get; }
    public bool IsAvailable(string name) => _private.ContainsKey(name) || Installed.Value.Contains(name);

    public ReportFontResolution Resolve(Font font)
    {
        var style = font.Style & (FontStyle.Bold | FontStyle.Italic);
        var missing = !IsAvailable(font.Family);
        var family = missing ? _fallback ?? SKTypeface.Default.FamilyName : font.Family;
        if (_private.TryGetValue(family, out var variants))
        {
            var face = variants.FirstOrDefault(v => v.Style == style)
                ?? variants.FirstOrDefault(v => v.Style == FontStyle.Regular) ?? variants[0];
            return new(face.Family, face.Style, face, missing, face.Style != style);
        }
        // Cache only installed families and the fixed default, never arbitrary input names.
        var canonical = Installed.Value.TryGetValue(family, out var name) ? name : SKTypeface.Default.FamilyName;
        var resolution = SystemFaces.GetOrAdd((canonical, style), static key =>
        {
            var resolved = SKTypeface.FromFamilyName(key.Family, key.Style.ToSKFontStyle()) ?? SKTypeface.Default;
            var actual = SkiaFontFaces.StyleOf(resolved);
            return new ReportFontResolution(resolved.FamilyName, actual, null, false, actual != key.Style);
        });
        return missing ? resolution with { FamilyMissing = true } : resolution;
    }
}
