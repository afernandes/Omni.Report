namespace Reporting.Output.Pdf;

/// <summary>Builds an immutable configuration for one host registration.</summary>
public sealed class PdfOptionsBuilder : PdfSettingsBuilder<PdfOptionsBuilder>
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

    private protected override PdfOptionsBuilder Change(Func<PdfExportOptions, PdfExportOptions> update)
    {
        _options = update(_options);
        return this;
    }

    public PdfOptionsBuilder Defaults(Action<PdfOptionsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(this);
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
