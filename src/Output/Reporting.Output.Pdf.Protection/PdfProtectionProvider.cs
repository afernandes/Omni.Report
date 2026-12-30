namespace Reporting.Output.Pdf.Protection;

/// <summary>Shared across scopes. Only accepts fresh renderer output through the protected exporter.</summary>
public sealed class PdfProtectionProvider : IDisposable
{
    private readonly SemaphoreSlim _slots;
    private readonly PdfProtectionOptions _options;

    public PdfProtectionProvider(PdfProtectionOptions? options = null)
    {
        _options = options ?? new();
        _options.Validate();
        _slots = new(_options.MaxConcurrentJobs, _options.MaxConcurrentJobs);
    }

    internal PdfPermissions Defaults => _options.Defaults;

    internal async Task WriteAsync(PdfProtectionDecision authorization, PdfPermissions permissions,
        Func<Stream, Task> render, Stream output, IProgress<PdfProtectionStage>? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite || (output.CanSeek && (output.Position != 0 || output.Length != 0)))
            throw new ArgumentException("Protection requires an empty writable destination.", nameof(output));
        void Enter(PdfProtectionStage stage)
        {
            token.ThrowIfCancellationRequested();
            progress?.Report(stage);
            token.ThrowIfCancellationRequested();
        }

        Enter(PdfProtectionStage.Waiting);
        await _slots.WaitAsync(token).ConfigureAwait(false);
        try
        {
            Enter(PdfProtectionStage.Rendering);
            using var source = new PdfValidationBuffer(_options.MaxDocumentBytes);
            await render(source).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            source.Seal();
            Enter(PdfProtectionStage.Protecting);
            using var result = new PdfValidationBuffer(_options.MaxDocumentBytes);
            try
            {
                PdfSharpProtection.Write(source, result, permissions, authorization, token);
                result.Seal();
                Enter(PdfProtectionStage.Verifying);
                PdfSharpProtection.Verify(result, authorization, permissions);
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                throw new InvalidDataException("The protected PDF could not be created or verified.");
            }
            catch (Exception)
            {
                throw new OperationCanceledException(token);
            }

            Enter(PdfProtectionStage.Delivering);
            result.Position = 0;
            await DeliverAsync(result, output, token).ConfigureAwait(false);
        }
        finally
        {
            _slots.Release();
        }
    }

    private static async Task DeliverAsync(Stream result, Stream output, CancellationToken token)
    {
        try
        {
            await result.CopyToAsync(output, 65536, token).ConfigureAwait(false);
        }
        catch
        {
            try
            {
                if (output.CanSeek)
                {
                    output.SetLength(0);
                    output.Position = 0;
                }
            }
            catch (Exception error) when (error is IOException or NotSupportedException or ObjectDisposedException)
            {
                // Keep the original transfer error when rollback is unsupported.
            }
            throw;
        }
    }

    public void Dispose() => _slots.Dispose();
}
