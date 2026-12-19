using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Reporting.DataSources.WebService;

/// <summary>One execution. The first response supplies the schema, subsequent GETs are demand driven.</summary>
internal sealed class HttpPageReader(HttpReportEndpoint endpoint, string target, Dictionary<string, string> headers,
    SourceRequest request, HttpPagination options, Func<SourceOperation, bool> authorize) : IReportDataSource, ICollectionSource
{
    private readonly HttpPageTargets _targets = new(endpoint.Origin, target, options);
    private readonly HashSet<string> _visited = new(StringComparer.Ordinal);
    private int _remaining = Math.Min(options.MaxBytes, request.ByteLimit ?? int.MaxValue);
    private HttpPage? _first;

    public string Name => "Json";
    public IReportRecordSchema Schema { get; private set; } = null!;
    public IReadOnlyList<string> Collections => [request.Collection];

    internal async ValueTask<IReportDataSource> OpenAsync(CancellationToken token)
    {
        _first = await FetchAsync(_targets.First, token).ConfigureAwait(false);
        Schema = _first.Table.Schema;
        return this;
    }

    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var page = Interlocked.Exchange(ref _first, null)
            ?? throw new InvalidOperationException("Open a new paged source for each execution.");
        int rows = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Schema.Fields.Count == 0) Schema = page.Table.Schema;
            await foreach (var row in page.Table.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (rows >= options.MaxRows) throw new HttpSourceException("HTTP row limit exceeded.");
                rows++;
                yield return row;
                if (rows == request.RowLimit) yield break;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var next = _targets.Next(page, _visited.Count, rows);
            if (next is null) yield break;
            page = await FetchAsync(next, cancellationToken).ConfigureAwait(false);
        }
    }

    private ValueTask<HttpPage> FetchAsync(string destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_visited.Count >= options.MaxPages) throw new HttpSourceException("HTTP page limit exceeded.");
        if (_remaining <= 0) throw new HttpSourceException("HTTP response size limit exceeded.");
        if (!_visited.Add(destination)) throw new HttpSourceException("Repeated HTTP continuation.");
        if (!authorize(request.Operation)) throw new HttpSourceException("Resource access denied.");
        return endpoint.SendAsync<HttpPage>(destination, headers, WebServiceResponseFormat.Json, _remaining, ParseAsync, token);
    }

    private async ValueTask<HttpPage> ParseAsync(Stream input, int limit, CancellationToken token)
    {
        using var buffer = await SourceBuffer.ReadAsync(input, limit,
            () => new HttpSourceException("HTTP response size limit exceeded."), token).ConfigureAwait(false);
        _remaining -= (int)buffer.Length;
        using var document = await JsonDocument.ParseAsync(buffer, cancellationToken: token).ConfigureAwait(false);
        var root = document.RootElement;
        var items = Select(root, request.Collection);
        if (items.ValueKind != JsonValueKind.Array) throw new HttpSourceException("Expected a JSON array.");
        string? continuation = null;
        if (options.Path.Length > 0)
        {
            var property = Select(root, options.Path);
            if (property.ValueKind == JsonValueKind.String)
            {
                continuation = property.GetString();
            }
            else if (property.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
            {
                throw new HttpSourceException("Expected a string continuation.");
            }
        }
        return new HttpPage(JsonTable.FromElement(items, rows: request.RowLimit, token: token), items.GetArrayLength(), continuation);
    }

    private static JsonElement Select(JsonElement node, string path)
    {
        if (path.Length == 0) return node;
        foreach (var part in path.Split('.'))
        {
            if (node.ValueKind != JsonValueKind.Object) throw new HttpSourceException("Invalid HTTP response path.");
            JsonElement found = default;
            foreach (var property in node.EnumerateObject())
            {
                if (!property.NameEquals(part)) continue;
                if (found.ValueKind != JsonValueKind.Undefined) throw new HttpSourceException("Duplicate response property.");
                found = property.Value;
            }
            if (found.ValueKind == JsonValueKind.Undefined) return default;
            node = found;
        }
        return node;
    }
}
