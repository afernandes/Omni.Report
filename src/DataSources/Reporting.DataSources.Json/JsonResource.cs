namespace Reporting.DataSources.Json;

/// <summary>Creates an authorized JSON resource from a host stream factory. Each read owns its stream.</summary>
public static class JsonResource
{
    /// <summary>Registers a stable resource identifier. File names and credentials stay inside the factory.</summary>
    public static CatalogSource Create(string id, string title, Func<SourceOperation, bool> authorize,
        Func<CancellationToken, ValueTask<Stream>> open, int maxBytes = 64 * 1024 * 1024)
        => new("json", id, title, authorize, async (request, token) =>
        {
            await using var stream = await open(token);
            return await JsonTable.ReadAsync(stream, request.Collection, Math.Min(request.ByteLimit ?? maxBytes, maxBytes),
                request.RowLimit, token);
        })
        { SampleFormat = SourceSampleFormat.Json };
}
