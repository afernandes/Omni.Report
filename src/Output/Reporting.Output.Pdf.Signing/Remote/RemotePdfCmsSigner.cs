namespace Reporting.Output.Pdf.Signing;

/// <summary>Submit once. Resolve an ambiguous transport outcome using only a status query.</summary>
public sealed class RemotePdfCmsSigner : IPdfCmsSigner
{
    private readonly IRemoteCmsService _service;
    private readonly TimeSpan _timeout;

    public RemotePdfCmsSigner(IRemoteCmsService service, TimeSpan timeout)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromMinutes(10))
            throw new ArgumentOutOfRangeException(nameof(timeout));
        _timeout = timeout;
    }

    public async ValueTask<byte[]> SignAsync(Guid operationId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (operationId == Guid.Empty) throw new ArgumentException("An operation ID is required.", nameof(operationId));
        try
        {
            using var submit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            submit.CancelAfter(_timeout);
            return await _service.SubmitAsync(operationId, content, submit.Token).WaitAsync(submit.Token).ConfigureAwait(false);
        }
        catch (Exception error) when (IsAmbiguous(error))
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        try
        {
            using var query = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            query.CancelAfter(_timeout);
            var signature = await _service.FindAsync(operationId, query.Token).WaitAsync(query.Token).ConfigureAwait(false);
            return signature ?? throw new PdfSigningOutcomeUnknownException(operationId);
        }
        catch (Exception error) when (IsAmbiguous(error))
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new PdfSigningOutcomeUnknownException(operationId);
        }
    }

    private static bool IsAmbiguous(Exception error) =>
        error is TimeoutException or OperationCanceledException or IOException ||
        error is HttpRequestException request && (request.StatusCode is null || (int)request.StatusCode >= 500);
}
