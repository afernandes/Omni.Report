using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.DataConnect;

internal sealed class DeniedSecretResolver : ISecretResolver
{
    public Task<string?> ResolveAsync(string secretName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("The host must authorize secret resolution for this connection.");
    }
}
