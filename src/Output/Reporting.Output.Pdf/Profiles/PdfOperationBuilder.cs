namespace Reporting.Output.Pdf;

/// <summary>Changes for one file. Only explicitly requested properties override host defaults.</summary>
public sealed class PdfOperationBuilder : PdfSettingsBuilder<PdfOperationBuilder>
{
    private readonly List<Func<PdfExportOptions, PdfExportOptions>> _changes = [];
    private PdfProfile? _profile;

    private PdfPermissionsBuilder? _permissions;
    public IProgress<PdfProtectionStage>? Progress { get; private set; }

    public PdfOperationBuilder ProtectionProgress(IProgress<PdfProtectionStage> progress)
    {
        Progress = progress ?? throw new ArgumentNullException(nameof(progress));
        return this;
    }

    public bool HasChanges => _permissions is not null || _profile.HasValue || _changes.Count != 0;

    public PdfOperationBuilder Protection(Action<PdfPermissionsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_permissions ??= new());
        return this;
    }

    /// <summary>Returns the effective request for preview before authorization.</summary>
    public PdfPermissions PreviewPermissions(PdfPermissions defaults) => ResolvePermissions(defaults) ?? defaults;

    public PdfProfile EffectiveProfile(PdfProfile fallback) => _profile ?? fallback;

    internal PdfPermissions? ResolvePermissions(PdfPermissions defaults) => _permissions?.Build(defaults);

    public async ValueTask<IReportExporter> PrepareDownloadAsync(IReportExporter exporter, string documentName,
        int pageCount, PageRange? selection, IPdfDownloadPolicy? policy, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_permissions is not null && policy is null)
            throw new InvalidOperationException("PDF protection requires a server policy.");

        if (_profile.HasValue || _changes.Count != 0)
        {
            if (exporter is not IConfigurablePdfExporter configurable)
                throw new NotSupportedException("This PDF exporter does not support per-file settings.");
            var rendering = new PdfOperationBuilder { _profile = _profile };
            rendering._changes.AddRange(_changes);
            var configured = configurable.WithOptions(rendering);
            if (exporter is ISignedPdfExporter && configured is not ISignedPdfExporter)
                throw new InvalidOperationException("A signed download must preserve the signing operation.");
            exporter = configured;
        }

        if (policy is null) return exporter;
        var result = await policy.PrepareAsync(exporter, documentName, pageCount, selection,
            ResolvePermissions(policy.Defaults), token, progress: Progress).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return result;
    }

    public PdfOperationBuilder Profile(PdfProfile profile)
    {
        _profile = profile;
        return this;
    }

    private protected override PdfOperationBuilder Change(Func<PdfExportOptions, PdfExportOptions> update)
    {
        _changes.Add(update);
        return this;
    }

    public PdfExportOptions ApplyTo(PdfExportOptions defaults)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        if (_permissions is not null)
            throw new InvalidOperationException("Use a protected PDF exporter for this request.");
        return ApplyRendering(defaults);
    }

    internal PdfExportOptions ApplyRendering(PdfExportOptions defaults)
    {
        var options = defaults.ForPurpose(PdfPurpose.Download, _profile);
        foreach (var change in _changes) options = change(options);
        options.Validate();
        return options;
    }
}
