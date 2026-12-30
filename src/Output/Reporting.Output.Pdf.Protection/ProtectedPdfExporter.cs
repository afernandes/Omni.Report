using Reporting.Layout;
using Reporting.Rendering.Skia;

namespace Reporting.Output.Pdf.Protection;

/// <summary>Explicit protected output. Ordinary browser downloads also consult this scoped policy.</summary>
public sealed class ProtectedPdfExporter : IPdfDownloadPolicy
{
    private readonly PdfProtectionProvider _provider;
    private readonly IPdfProtectionPolicy _policy;
    private readonly PdfExportOptions _pdf;

    public ProtectedPdfExporter(PdfProtectionProvider provider, IPdfProtectionPolicy policy,
        PdfExportOptions? options = null)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        _pdf = options ?? PdfExportOptions.Default;
    }

    public PdfProtectionPrompt? Prompt => _policy.Prompt;

    public PdfPermissions Defaults => _provider.Defaults;

    public async Task ExportAsync(RenderedReport report, Stream output, Action<PdfOperationBuilder>? configure = null,
        CancellationToken cancellationToken = default, PageRange? selection = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        var operation = await CreateAsync(report.Name, report.PageCount, selection, configure, cancellationToken)
            .ConfigureAwait(false);
        if (selection is { } range)
            await operation.ExportAsync(report, output, range, cancellationToken).ConfigureAwait(false);
        else
            await operation.ExportAsync(report, output, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExportAsync(IPreparedPageSource report, Stream output, Action<PdfOperationBuilder>? configure = null,
        CancellationToken cancellationToken = default, PageRange? selection = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        var operation = await CreateAsync(report.Name, report.PageCount, selection, configure, cancellationToken)
            .ConfigureAwait(false);
        await operation.ExportAsync(report, output, selection, cancellationToken).ConfigureAwait(false);
    }

    public async Task DrawAsync(string title, Stream output, Action<SkiaPdfRenderingContext> draw,
        Action<PdfOperationBuilder>? configure = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draw);
        cancellationToken.ThrowIfCancellationRequested();
        var operation = new PdfOperationBuilder();
        configure?.Invoke(operation);
        var options = operation.ApplyRendering(_pdf);
        var request = new PdfProtectionRequest(Guid.NewGuid(), title, null, null, options.Profile, false, true,
            operation.ResolvePermissions(Defaults) ?? Defaults);
        var grant = await AuthorizeAsync(request, operation.Progress, cancellationToken).ConfigureAwait(false);
        await _provider.WriteAsync(grant, request.Permissions, stream =>
        {
            using var canvas = options.CreateCanvasContext(stream, title, leaveOpen: true);
            draw(canvas);
            return Task.CompletedTask;
        }, output, operation.Progress, cancellationToken).ConfigureAwait(false);
    }

    private ValueTask<IReportExporter> CreateAsync(string name, int count, PageRange? selection,
        Action<PdfOperationBuilder>? configure, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var operation = new PdfOperationBuilder();
        configure?.Invoke(operation);
        return PrepareAsync(new SkiaPdfExporter(operation.ApplyRendering(_pdf)), name, count, selection,
            operation.ResolvePermissions(Defaults) ?? Defaults, token, progress: operation.Progress);
    }

    public async ValueTask<IReportExporter> PrepareAsync(IReportExporter exporter, string documentName,
        int pageCount, PageRange? selection, PdfPermissions? requested, CancellationToken cancellationToken,
        PdfPurpose purpose = PdfPurpose.Download, IProgress<PdfProtectionStage>? progress = null)
    {
        if (!Enum.IsDefined(purpose)) throw new ArgumentOutOfRangeException(nameof(purpose));
        if (pageCount <= 0 || selection is { } range && (range.From < 1 || range.To > pageCount))
            throw new ArgumentOutOfRangeException(nameof(pageCount));
        if (purpose == PdfPurpose.Download && Prompt?.Required == true)
            requested ??= Defaults;
        var request = new PdfProtectionRequest(Guid.NewGuid(), documentName, pageCount, selection,
            (exporter as IProfiledPdfExporter)?.Profile ?? PdfProfile.Standard, exporter is ISignedPdfExporter,
            requested is not null, requested ?? Defaults, purpose);
        var decision = await AuthorizeAsync(request, progress, cancellationToken).ConfigureAwait(false);
        if (!request.ProtectionRequested && decision.Mode != PdfProtectionMode.Required) return exporter;
        if (exporter is not SkiaPdfExporter renderer)
            throw new NotSupportedException("Protection requires a standard OmniReport PDF.");
        return new ProtectedPdfOperation(renderer, _provider, request, decision, progress);
    }

    private async ValueTask<PdfProtectionDecision> AuthorizeAsync(PdfProtectionRequest request,
        IProgress<PdfProtectionStage>? progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (OperatingSystem.IsBrowser()) throw new PlatformNotSupportedException("PDF protection requires a server.");
        if (!Enum.IsDefined(request.Permissions.Printing))
            throw new ArgumentOutOfRangeException(nameof(request));
        if (request.ProtectionRequested)
        {
            RequireStandard(request);
            if (Prompt is { AllowPermissionChanges: false } && request.Permissions != Defaults)
                throw new UnauthorizedAccessException("PDF permissions are locked.");
        }

        progress?.Report(PdfProtectionStage.Authorizing);
        token.ThrowIfCancellationRequested();
        PdfProtectionDecision? decision;
        try
        {
            decision = await _policy.AuthorizeAsync(request, token).ConfigureAwait(false);
        }
        catch (Exception)
        {
            token.ThrowIfCancellationRequested();
            throw new UnauthorizedAccessException("PDF authorization failed.");
        }

        token.ThrowIfCancellationRequested();
        if (decision is null) throw new UnauthorizedAccessException("PDF download denied.");
        if (request.ProtectionRequested || decision.Mode == PdfProtectionMode.Required)
        {
            RequireStandard(request);
            if (decision.Mode == PdfProtectionMode.Disabled || decision.User is null || decision.Owner is null)
                throw new UnauthorizedAccessException("PDF protection was not authorized.");
        }

        return decision;
    }

    private static void RequireStandard(PdfProtectionRequest request)
    {
        if (request.Profile != PdfProfile.Standard || request.IsSigned || request.Purpose != PdfPurpose.Download)
            throw new InvalidOperationException("Protection requires unsigned standard PDF.");
    }
}
