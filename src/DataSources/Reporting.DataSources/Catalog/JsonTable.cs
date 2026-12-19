using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Reporting.DataSources;

/// <summary>Bounded JSON table shared by manual discovery and authorized JSON resources.
/// Nested arrays are independent tables. One path is traversed per read.</summary>
public sealed class JsonTable : IReportDataSource, ICollectionSource
{
    private readonly JsonElement _root;
    private readonly int? _limit;

    /// <inheritdoc />
    public string Name => "Json";
    /// <inheritdoc />
    public IReportRecordSchema Schema { get; }
    /// <inheritdoc />
    public IReadOnlyList<string> Collections { get; }
    /// <summary>Effective collection, including the first array selected during discovery.</summary>
    public string Collection { get; }

    private JsonTable(JsonElement root, string selector, int? limit, CancellationToken token)
    {
        _limit = limit;
        _root = root;
        var collections = new HashSet<string>(StringComparer.Ordinal);
        FindCollections(root, "", collections, token);
        if (root.ValueKind == JsonValueKind.Object && (collections.Count == 0 || Flatten(root).Any()))
            collections.Add("");
        Collections = collections.ToArray();
        Collection = selector.Length == 0 && !collections.Contains("") ? Collections.FirstOrDefault() ?? "" : selector;
        if (!collections.Contains(Collection)) throw new InvalidDataException("Unknown JSON collection.");
        var types = new Dictionary<string, Type?>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Items(token).Take(Math.Min(limit ?? 100, 100)))
        {
            token.ThrowIfCancellationRequested();
            foreach (var (path, element) in Flatten(item))
            {
                var type = element.ValueKind switch
                {
                    JsonValueKind.Null => null,
                    JsonValueKind.True or JsonValueKind.False => typeof(bool),
                    JsonValueKind.Number when element.TryGetInt64(out _) => typeof(long),
                    JsonValueKind.Number => typeof(decimal),
                    _ => TypeInference.Coerce(element.GetString()).Type
                };
                var previous = types.GetValueOrDefault(path);
                types[path] = previous is null ? type : type is null ? previous : TypeInference.WidenType(previous, type);
                if (types.Count > 512) throw new InvalidDataException("Too many JSON columns.");
            }
        }
        Schema = new ReportRecordSchema(types.Select(pair => new ReportField(pair.Key, pair.Value ?? typeof(string))));
    }

    /// <summary>Parses a transient sample without storing it in a report.</summary>
    public static JsonTable Sample(string text, string collection = "", int rows = 50, int bytes = 5242880)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        if (Encoding.UTF8.GetByteCount(text) > bytes) throw new InvalidDataException("JSON input limit exceeded.");
        using var document = JsonDocument.Parse(text);
        return new(document.RootElement.Clone(), collection, rows, default);
    }

    /// <summary>Creates an independent table from an already bounded JSON value.</summary>
    public static JsonTable FromElement(JsonElement value, string collection = "", int? rows = null,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        return new(value.Clone(), collection, rows, token);
    }

    /// <summary>Reads at most the allowed decoded bytes plus one sentinel byte before parsing.</summary>
    public static async ValueTask<JsonTable> ReadAsync(Stream stream, string collection, int maxBytes,
        int? rows, CancellationToken token = default)
    {
        using var buffer = await SourceBuffer.ReadAsync(stream, maxBytes,
            () => new InvalidDataException("JSON input limit exceeded."), token).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(buffer, cancellationToken: token);
        return FromElement(document.RootElement, collection, rows, token);
    }

    private static void FindCollections(JsonElement node, string path, HashSet<string> result, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (node.ValueKind == JsonValueKind.Array)
        {
            if (result.Add(path) && result.Count > 256) throw new InvalidDataException("Too many JSON collections.");
            foreach (var row in node.EnumerateArray().Take(100))
            {
                if (row.ValueKind == JsonValueKind.Object) FindCollections(row, path, result, token);
            }
        }
        if (node.ValueKind != JsonValueKind.Object) return;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in node.EnumerateObject())
        {
            if (!names.Add(property.Name)) throw new InvalidDataException("Duplicate JSON key.");
            if (property.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
                FindCollections(property.Value, Path(path, property.Name), result, token);
        }
    }

    private static string Path(string parent, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains('.') || name.Length + parent.Length > 512)
            throw new InvalidDataException("Ambiguous JSON field path.");
        return parent.Length == 0 ? name : $"{parent}.{name}";
    }

    private IEnumerable<JsonElement> Items(CancellationToken token)
    {
        var segments = Collection.Split('.', StringSplitOptions.RemoveEmptyEntries);
        return Traverse(_root, 0);

        IEnumerable<JsonElement> Traverse(JsonElement node, int index)
        {
            token.ThrowIfCancellationRequested();
            if (node.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in node.EnumerateArray())
                {
                    if (index == segments.Length)
                    {
                        yield return row;
                    }
                    else
                    {
                        foreach (var item in Traverse(row, index)) yield return item;
                    }
                }
            }
            else if (node.ValueKind == JsonValueKind.Object)
            {
                if (index == segments.Length)
                {
                    yield return node;
                }
                else if (node.TryGetProperty(segments[index], out var child))
                {
                    foreach (var item in Traverse(child, index + 1)) yield return item;
                }
            }
        }
    }

    private static IEnumerable<(string, JsonElement)> Flatten(JsonElement item, string parent = "")
    {
        if (item.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Expected a JSON object.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in item.EnumerateObject())
        {
            if (!names.Add(property.Name)) throw new InvalidDataException("Duplicate JSON key.");
            var path = Path(parent, property.Name);
            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                foreach (var child in Flatten(property.Value, path)) yield return child;
            }
            else if (property.Value.ValueKind != JsonValueKind.Array)
            {
                yield return (path, property.Value);
            }
        }
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var count = 0;
        foreach (var item in Items(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (count++ == _limit) yield break;
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var (path, value) in Flatten(item))
            {
                values[path] = value.ValueKind switch
                {
                    JsonValueKind.Null => null,
                    JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Number when value.TryGetInt64(out var integer) => integer,
                    _ => value.GetDecimal()
                };
            }
            yield return new DictionaryRecord(Schema, values);
        }
    }
}
