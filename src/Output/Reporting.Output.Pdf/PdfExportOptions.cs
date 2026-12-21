namespace Reporting.Output.Pdf;

/// <summary>Document metadata, font embedding and raster image policy for all PDF export paths.</summary>
public sealed record PdfExportOptions
{
    public string? Title { get; init; }
    public string? Author { get; init; }
    public string? Subject { get; init; }
    public string? Keywords { get; init; }

    /// <summary>Producer string — typically the library version. Defaults to "OmniReport".</summary>
    public string Producer { get; init; } = "OmniReport";

    /// <summary>Creator application string (e.g. "OmniReport Designer 0.1").</summary>
    public string? Creator { get; init; }

    /// <summary>Optional creation date stamp. Defaults to <see cref="DateTimeOffset.UtcNow"/>.</summary>
    public DateTime? CreationDate { get; init; }

    /// <summary>Allows lossy JPEG encoding of opaque raster images. Defaults to lossless output.
    /// Existing JPEG streams may be embedded directly. Transparent images retain their alpha channel.</summary>
    public bool CompressImages { get; init; }

    /// <summary>JPEG quality from 1 to 100 when compression is enabled. Higher values favor fidelity.</summary>
    public int ImageQuality { get; init; } = 90;

    /// <summary>Optional resolution limit for raster images at their printed size, including watermarks.
    /// Independent of JPEG encoding. Null preserves source resolution. Never enlarges an image.</summary>
    public int? MaxImageDpi { get; init; }

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ImageQuality, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ImageQuality, 100);
        if (MaxImageDpi is { } dpi) ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi, nameof(MaxImageDpi));
    }

    /// <summary>Embeds only the glyphs the report uses from each font instead of the whole font program. Defaults
    /// to <see langword="true"/>: a one-page report otherwise carries every font file it touches — over a megabyte
    /// for two Arial weights, tens of megabytes for a CJK font.</summary>
    /// <remarks>Turn it off only when the recipient must edit text in the PDF with characters the report does not
    /// contain. A font that cannot be subsetted (license flags, variable fonts, platform without the native
    /// subsetter) is embedded whole regardless of this setting.</remarks>
    public bool SubsetFonts { get; init; } = true;

    public static readonly PdfExportOptions Default = new();
}
