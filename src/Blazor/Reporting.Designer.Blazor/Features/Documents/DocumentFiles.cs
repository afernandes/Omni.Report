using Reporting.Designer.Blazor.ViewModels;
using Reporting.Serialization;

namespace Reporting.Designer.Blazor.Features.Documents;

/// <summary>Converts native files and routes writes to the host or browser.</summary>
internal sealed class DocumentFiles(
    DesignerState state,
    IReportStorage? storage,
    Func<string, string, byte[], CancellationToken, Task> download)
{
    public bool HasLibrary => storage is not null;

    public Task<IReadOnlyList<string>> ListAsync(CancellationToken token) =>
        Library.ListAsync(token);

    public Task<byte[]> ReadAsync(string name, CancellationToken token) =>
        Library.ReadAsync(name, token);

    private IReportStorage Library => storage ?? throw new InvalidOperationException("No report storage registered.");

    private IReportSerializer Serializer(string name) =>
        name.EndsWith(".repjson", StringComparison.OrdinalIgnoreCase)
            ? new RepJsonSerializer(state.Components)
            : new RepxSerializer(migrations: null, components: state.Components);

    public ReportDefinition Decode(string name, byte[] content, bool rdl, bool strict) =>
        rdl ? new RdlExporter { StrictMode = strict }.LoadFromBytes(content)
            : Serializer(name).LoadFromBytes(content);

    public static string? NormalizeName(string value)
    {
        var name = value.Trim();
        if (name is "" or "." or ".." || name.IndexOfAny(['/', '\\', ':']) >= 0) return null;
        return name.EndsWith(".repjson", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".repx", StringComparison.OrdinalIgnoreCase) ? name : name + ".repx";
    }

    public async Task<byte[]> WriteAsync(string name, ReportDefinition snapshot, bool createOnly, CancellationToken token)
    {
        var content = Serializer(name).SaveToBytes(snapshot);
        if (storage is null)
            await DownloadAsync(name, content, token);
        else
            await storage.SaveAsync(name, content, createOnly, token);
        return content;
    }

    public Task CopyAsync(string name, ReportDefinition snapshot, CancellationToken token) =>
        DownloadAsync(name, Serializer(name).SaveToBytes(snapshot), token);

    private Task DownloadAsync(string name, byte[] content, CancellationToken token)
    {
        var json = name.EndsWith(".repjson", StringComparison.OrdinalIgnoreCase);
        return download(name, json ? "application/json" : "application/xml", content, token);
    }
}
