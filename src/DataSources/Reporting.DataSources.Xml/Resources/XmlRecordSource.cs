using System.Runtime.CompilerServices;
using System.Xml;

namespace Reporting.DataSources.Xml;

internal sealed class XmlRecordSource(Func<CancellationToken, ValueTask<Stream>> open, string selector,
    int? limit, int? byteLimit, long maxCharacters, bool ownsStream) : IReportDataSource, ICollectionSource
{
    public string Name => "Xml";
    public IReportRecordSchema Schema { get; private set; } = new ReportRecordSchema([]);
    public IReadOnlyList<string> Collections { get; private set; } = [];

    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (byteLimit is null && selector.Length == 0) throw new InvalidDataException("Select an XML collection.");
        var input = await open(cancellationToken).ConfigureAwait(false);
        await using var owner = ownsStream ? input : null;
        using var buffer = byteLimit is int bytes
            ? await SourceBuffer.ReadAsync(input, bytes, () => new XmlSampleLimitException(bytes), cancellationToken).ConfigureAwait(false) : null;
        var path = selector;
        if (buffer is not null)
        {
            Collections = await XmlInput.DiscoverAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (path.Length == 0) path = Collections.FirstOrDefault() ?? "";
        }
        var types = new Dictionary<string, Type?>(StringComparer.Ordinal);
        var count = 0;
        await foreach (var row in Rows(buffer ?? input, path, cancellationToken).ConfigureAwait(false))
        {
            var values = new Dictionary<string, object?>(StringComparer.Ordinal);
            var changed = false;
            foreach (var (key, value) in row.Values)
            {
                values.Add(key, value);
                if (!limit.HasValue && types.ContainsKey(key)) continue;
                var known = types.TryGetValue(key, out var previous);
                var candidate = !limit.HasValue ? typeof(string) : value is null ? null : Infer(value);
                var type = previous is null ? candidate : candidate is null ? previous : TypeInference.WidenType(previous, candidate);
                changed |= !known || type != previous;
                types[key] = type;
                if (types.Count > 512) throw new InvalidDataException("Too many XML columns.");
            }
            if (changed)
            {
                Schema = new ReportRecordSchema(types.Select(pair => new ReportField(pair.Key, pair.Value ?? typeof(string))));
            }
            yield return new DictionaryRecord(Schema, values);
            if (++count == limit) yield break;
        }
        if (count == 0 && limit is null) throw new InvalidDataException("No rows match the XML collection.");
    }

    private static Type Infer(string value)
    {
        var type = TypeInference.Coerce(value).Type;
        return type == typeof(int) ? typeof(long) : type;
    }

    private async IAsyncEnumerable<XmlRow> Rows(Stream input, string path,
        [EnumeratorCancellation] CancellationToken token)
    {
        using var stream = new XmlReadStream(input, token);
        using var reader = XmlReader.Create(stream, XmlInput.Settings(true, maxCharacters));
        var segments = path.Split('/');
        var matched = 0;
        XmlRow? row = null;
        while (await ReadNextAsync(reader).ConfigureAwait(false))
        {
            token.ThrowIfCancellationRequested();
            if (reader.NodeType == XmlNodeType.Element)
            {
                var name = XmlInput.Name(reader);
                if (row is null)
                {
                    matched = Math.Min(matched, reader.Depth);
                    if (reader.Depth != matched || matched >= segments.Length || segments[matched] != name) continue;
                    if (++matched < segments.Length) continue;
                    row = new XmlRow(reader.Depth);
                }
                row.Start(reader, name);
                if (!reader.IsEmptyElement) continue;
            }
            else if (row is not null && reader.NodeType == XmlNodeType.EndElement)
            {
                row.End(reader.Depth);
            }
            else
            {
                if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace)
                    row?.Text(reader);
                continue;
            }
            if (row.Depth != reader.Depth) continue;
            yield return row;
            row = null;
        }
    }

    private static async Task<bool> ReadNextAsync(XmlReader reader)
    {
        try
        {
            return await reader.ReadAsync().ConfigureAwait(false);
        }
        catch (XmlException error)
        {
            throw new InvalidDataException($"Invalid or prohibited XML at line {error.LineNumber}.");
        }
    }
}
