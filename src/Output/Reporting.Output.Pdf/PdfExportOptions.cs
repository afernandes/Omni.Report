using Reporting.Paper;

namespace Reporting.Output.Pdf;

/// <summary>Document metadata, font embedding and raster image policy for all PDF export paths.</summary>
public sealed record PdfExportOptions
{
    internal Reporting.Paper.PageFormDestination FormDestination { get; init; } = Reporting.Paper.PageFormDestination.Export;

    /// <summary>Allow the configured form to be drawn.</summary>
    public bool IncludePageForm { get; init; } = true;
    internal PaperMode PrintPaper { get; init; }
    internal PaperMode EffectivePaper => FormDestination == PageFormDestination.Print
        ? PrintPaper : PaperMode.UseDocumentSettings;

    /// <summary>Selects paper for a single print PDF.</summary>
    public PdfExportOptions ForPrinting(PaperMode paper)
    {
        if (!Enum.IsDefined(paper)) throw new ArgumentOutOfRangeException(nameof(paper));
        return ForPurpose(PdfPurpose.Print) with { PrintPaper = paper };
    }

    public PdfProfile Profile { get; init; } = PdfProfile.Standard;

    /// <summary>Allow the user to switch between standard and archival downloads.</summary>
    public bool AllowProfileSelection { get; init; }

    /// <summary>Allow rendering an ordinary PDF for browser printing.</summary>
    public bool AllowBrowserPrinting { get; init; } = true;

    /// <summary>When set, archival output must pass this verifier before delivery.</summary>
    public IPdfArchiveValidator? ArchiveValidator { get; init; }

    public long MaxValidationBytes { get; init; } = 256L * 1024 * 1024;

    /// <summary>Creates a validated snapshot without changing this instance or its host policy.</summary>
    public PdfExportOptions ForExport(Action<PdfOperationBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var operation = new PdfOperationBuilder();
        configure(operation);
        return operation.ApplyTo(this);
    }

    public PdfExportOptions ForPurpose(PdfPurpose purpose, PdfProfile? requested = null)
    {
        Validate();
        if (!Enum.IsDefined(purpose)) throw new ArgumentOutOfRangeException(nameof(purpose));
        if (purpose == PdfPurpose.Print)
        {
            if (!AllowBrowserPrinting || requested is not (null or PdfProfile.Standard))
                throw new InvalidOperationException("Browser printing is not permitted by the PDF policy.");
            return this with { FormDestination = Reporting.Paper.PageFormDestination.Print, Profile = PdfProfile.Standard, AllowProfileSelection = false };
        }
        if (requested is null || requested == Profile)
        {
            return FormDestination == Reporting.Paper.PageFormDestination.Export
                ? this : this with { FormDestination = Reporting.Paper.PageFormDestination.Export };
        }
        if (!Enum.IsDefined(requested.Value)) throw new ArgumentOutOfRangeException(nameof(requested));
        if (!AllowProfileSelection) throw new InvalidOperationException("PDF profile selection is disabled.");
        return this with { FormDestination = Reporting.Paper.PageFormDestination.Export, Profile = requested.Value };
    }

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
        if (!Enum.IsDefined(Profile)) throw new ArgumentOutOfRangeException(nameof(Profile));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxValidationBytes);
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
