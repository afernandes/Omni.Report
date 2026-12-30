using Reporting.Layout;
using Reporting.Rendering.Skia;

namespace Reporting.Output.Pdf.Signing;

/// <summary>A separate server operation. Never selected implicitly for preview or printing.</summary>
public sealed class SignedPdfExporter
{
    private readonly PdfSigningOptions _options;
    private readonly IPdfSigningAuthorizer _authorizer;
    private readonly PdfExportOptions _rendering;

    public SignedPdfExporter(PdfSigningOptions options, IPdfSigningAuthorizer authorizer)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _options = options;
        _authorizer = authorizer ?? throw new ArgumentNullException(nameof(authorizer));
        _rendering = options.Pdf with { ArchiveValidator = null };
    }

    public SignedPdfExporter WithOptions(Action<PdfOperationBuilder> configure) =>
        new(_options with { Pdf = _options.Pdf.ForExport(configure) }, _authorizer);

    internal SignedPdfExporter WithOptions(PdfOperationBuilder operation) =>
        new(_options with { Pdf = operation.ApplyTo(_options.Pdf) }, _authorizer);

    internal PdfProfile Profile => _options.Pdf.Profile;

    internal bool Supports(PdfProfile profile) =>
        Enum.IsDefined(profile) && (profile == Profile || _options.Pdf.AllowProfileSelection) &&
        (profile != PdfProfile.PdfA2b || _options.Pdf.ArchiveValidator is not null);

    internal SignedPdfExporter ForDownload(PdfProfile profile)
    {
        if (!Supports(profile)) throw new InvalidOperationException("The requested PDF profile is unavailable.");
        return new(_options with { Pdf = _options.Pdf.ForPurpose(PdfPurpose.Download, profile) }, _authorizer);
    }

    internal Task ExportSelectionAsync(string name, IReadOnlyList<RenderedPage> pages, int pageCount,
        PageRange? selection, Stream output, CancellationToken token) =>
        RunAsync(name, pageCount, selection, output,
            stream => new SkiaPdfExporter(_rendering).ExportPagesAsync(name, pages, stream, token), token);

    public Task ExportAsync(RenderedReport report, Stream output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        return RunAsync(report.Name, report.PageCount, null, output,
            stream => new SkiaPdfExporter(_rendering).ExportAsync(report, stream, cancellationToken), cancellationToken);
    }

    public Task ExportAsync(IPreparedPageSource package, Stream output, PageRange? selection = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (selection is { } range && (range.From < 1 || range.To > package.PageCount))
            throw new ArgumentOutOfRangeException(nameof(selection));
        return RunAsync(package.Name, package.PageCount, selection, output, async stream =>
        {
            using var pages = package.OpenPages(selection is { } r ? Enumerable.Range(r.From - 1, r.Count) : null, cancellationToken);
            await new SkiaPdfExporter(_rendering).ExportPagesAsync(package.Name, pages, stream, cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task DrawAsync(string title, Stream output, Action<SkiaPdfRenderingContext> draw,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draw);
        return RunAsync(title, null, null, output, stream =>
        {
            using var canvas = _rendering.CreateCanvasContext(stream, title, leaveOpen: true);
            draw(canvas);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    private async Task RunAsync(string name, int? count, PageRange? selection, Stream output,
        Func<Stream, Task> render, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (OperatingSystem.IsBrowser()) throw new PlatformNotSupportedException("PDF signing requires a server.");
        if (count == 0) throw new InvalidOperationException("No pages to sign.");
        if (!output.CanWrite || (output.CanSeek && (output.Position != 0 || output.Length != 0)))
            throw new ArgumentException("Signing requires an empty writable destination.", nameof(output));
        token.ThrowIfCancellationRequested();
        var request = new PdfSigningRequest(Guid.NewGuid(), name, _rendering.Profile, count, selection);
        var grant = await _authorizer.AuthorizeAsync(request, token).ConfigureAwait(false);
        if (grant is null || (selection is { } range && range.Count != count && !grant.AllowPartialDocument))
            throw new UnauthorizedAccessException("PDF signing was not authorized.");
        token.ThrowIfCancellationRequested();
        await PdfSignatureVerifier.CheckIdentityAsync(grant, token).ConfigureAwait(false);
        grant.Timestamp?.Validate();
        var revision = await PrepareAsync(render, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var content = revision.Content();
        var result = grant.Signer is LocalPdfCmsSigner local
            ? local.SignContent(content, token)
            : await grant.Signer.SignAsync(request.OperationId, content.ToArray(), token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (result is null || result.Length > _options.SignatureCapacity)
            throw new InvalidDataException("Invalid signature size.");
        var cms = result.ToArray();
        var verified = PdfSignatureVerifier.Verify(content, cms, grant.Identity);
        if (grant.Timestamp is { } timestamp)
        {
            cms = await timestamp.AttachAsync(verified, _options.SignatureCapacity, token).ConfigureAwait(false);
            PdfSignatureVerifier.Verify(content, cms, grant.Identity);
        }
        var document = revision.Complete(cms);
        if (_rendering.Profile == PdfProfile.PdfA2b)
        {
            using var input = new MemoryStream(document, writable: false);
            if (!_options.Pdf.ArchiveValidator!.Validate(input, _rendering.Profile, token))
                throw new InvalidDataException("Signed PDF/A-2b verification failed.");
        }
        await PdfSignatureVerifier.CheckIdentityAsync(grant, token).ConfigureAwait(false);
        await output.WriteAsync(document, token).ConfigureAwait(false);
    }

    private async Task<PdfSignatureRevision> PrepareAsync(Func<Stream, Task> render, CancellationToken token)
    {
        using var file = new PdfValidationBuffer(_options.Limit);
        await render(file).ConfigureAwait(false);
        file.Seal();
        token.ThrowIfCancellationRequested();
        var original = new byte[checked((int)file.Length)];
        file.ReadExactly(original);
        return new PdfSignatureRevision(original, _options);
    }
}
