using Reporting.Designer.Blazor.Features.Documents;

namespace Reporting.Designer.Blazor.Tests;

internal sealed class TestReportStorage : IReportStorage
{
    public bool Reject { get; set; }
    public Dictionary<string, byte[]> Files { get; } = [];
    public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<string>>(Files.Keys.ToArray());

    public Task<byte[]> ReadAsync(string name, CancellationToken cancellationToken) => Task.FromResult(Files[name]);

    public Task SaveAsync(string name, byte[] content, bool createOnly, CancellationToken cancellationToken)
    {
        if (Reject || createOnly && Files.ContainsKey(name)) throw new IOException("Rejected");
        Files[name] = content;
        return Task.CompletedTask;
    }
}
