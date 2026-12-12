namespace Reporting.Designer.Blazor.Features.Documents;

/// <summary>Host-authorized document storage. Names are logical keys, never file system paths.</summary>
public interface IReportStorage
{
    Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken);
    Task<byte[]> ReadAsync(string name, CancellationToken cancellationToken);
    Task SaveAsync(string name, byte[] content, bool createOnly, CancellationToken cancellationToken);
}
