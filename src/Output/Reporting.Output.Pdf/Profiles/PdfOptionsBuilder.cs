namespace Reporting.Output.Pdf;

/// <summary>Builds an immutable configuration for one host registration.</summary>
public sealed class PdfOptionsBuilder
{
    private PdfExportOptions _options = PdfExportOptions.Default;

    public PdfOptionsBuilder Profile(PdfProfile profile, bool allowSelection = false)
    {
        _options = _options with { Profile = profile, AllowProfileSelection = allowSelection };
        return this;
    }

    public PdfOptionsBuilder BrowserPrinting(bool enabled)
    {
        _options = _options with { AllowBrowserPrinting = enabled };
        return this;
    }

    public PdfOptionsBuilder Metadata(string? title = null, string? author = null, string? creator = null,
        string? subject = null, string? keywords = null)
    {
        _options = _options with { Title = title, Author = author, Creator = creator, Subject = subject, Keywords = keywords };
        return this;
    }

    public PdfOptionsBuilder SubsetFonts(bool enabled = true)
    {
        _options = _options with { SubsetFonts = enabled };
        return this;
    }

    public PdfOptionsBuilder ImageQuality(int quality, int? maxImageDpi = null)
    {
        _options = _options with { CompressImages = true, ImageQuality = quality, MaxImageDpi = maxImageDpi };
        return this;
    }

    public PdfOptionsBuilder VerifyArchives(IPdfArchiveValidator validator, long maxBytes = 256L * 1024 * 1024)
    {
        ArgumentNullException.ThrowIfNull(validator);
        _options = _options with { ArchiveValidator = validator, MaxValidationBytes = maxBytes };
        return this;
    }

    public PdfExportOptions Build()
    {
        _options.Validate();
        return _options;
    }
}
