using System.Reflection;
using Reporting.Fonts;
using Reporting.Styling;

namespace Reporting.Rendering.Skia;

/// <summary>Builds a private font catalog without installing fonts on the machine.</summary>
public sealed class ReportFontBuilder
{
    private readonly List<ReportFontFace> _faces = [];
    private string? _fallback;
    private bool _strict;

    /// <summary>Registers a trusted file by its internal family and style.</summary>
    public ReportFontBuilder AddFile(string path, bool allowWebEmbedding = false)
    {
        using var stream = File.OpenRead(path);
        return AddStream(stream, allowWebEmbedding);
    }

    /// <summary>Registers a font from an assembly manifest resource.</summary>
    public ReportFontBuilder AddResource(Assembly assembly, string resourceName, bool allowWebEmbedding = false)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException("The embedded font was not found.", resourceName);
        return AddStream(stream, allowWebEmbedding);
    }

    /// <summary>Loads and disposes the streams supplied by the provider.</summary>
    public ReportFontBuilder AddProvider(IReportFontProvider provider, bool allowWebEmbedding = false)
    {
        foreach (var stream in provider.OpenFonts())
        {
            using (stream) AddStream(stream, allowWebEmbedding);
        }
        return this;
    }

    /// <summary>Reads from the current position and leaves the caller's stream open.</summary>
    public ReportFontBuilder AddStream(Stream stream, bool allowWebEmbedding = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.GetBuffer().AsMemory(0, checked((int)buffer.Length));
        if (bytes.Length < 12 || !(bytes.Span.StartsWith("OTTO"u8) || bytes.Span.StartsWith("true"u8)
            || bytes.Span.StartsWith("\0\u0001\0\0"u8)))
        {
            throw new InvalidDataException("Expected a TTF or OTF font.");
        }
        using var typeface = SkiaFontFaces.Load(bytes.Span);
        var style = SkiaFontFaces.StyleOf(typeface);
        if (_faces.Any(f => f.Style == style && string.Equals(f.Family, typeface.FamilyName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"The font '{typeface.FamilyName}' ({style}) is already registered.");
        _faces.Add(new ReportFontFace(typeface.FamilyName, style, bytes, allowWebEmbedding));
        return this;
    }

    /// <summary>Chooses a replacement family when a requested family is missing.</summary>
    public ReportFontBuilder UseFallback(string family)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        _fallback = family.Trim();
        return this;
    }

    /// <summary>Rejects a missing family or variant during rendering.</summary>
    public ReportFontBuilder UseStrictMode(bool enabled = true)
    {
        _strict = enabled;
        return this;
    }

    /// <summary>Creates an immutable resolver for use with ReportFonts.</summary>
    public IReportFontResolver Build() => new SkiaReportFontResolver(_faces.ToArray(), _fallback, _strict);
}
