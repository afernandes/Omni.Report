namespace Reporting.DataSources.Xml;

/// <summary>Optional bounded discovery and streaming XML records from authorized host resources.</summary>
public sealed class XmlResource : IXmlSampleReader
{
    /// <summary>Registers an exact record path and a fresh stream factory. Use XmlSourcePath.Create for namespaces.</summary>
    public static CatalogSource Create(string id, string title, Func<SourceOperation, bool> authorize,
        Func<CancellationToken, ValueTask<Stream>> open, string collection = "", long maxCharacters = 64 * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCharacters);
        return new("xml", id, title, authorize, (request, _) =>
            ValueTask.FromResult<IReportDataSource>(new XmlRecordSource(open, request.Collection,
                request.RowLimit, request.ByteLimit, maxCharacters, true)))
        {
            SampleFormat = SourceSampleFormat.Xml,
            DefaultCollection = collection
        };
    }

    /// <inheritdoc />
    public async Task<SourceSnapshot> SampleAsync(Stream stream, string collection, int rows, int bytes, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        var source = new XmlRecordSource(_ => ValueTask.FromResult(stream), collection, rows, bytes, bytes, false);
        var records = new List<IReportRecord>();
        await foreach (var row in source.ReadAsync(token).ConfigureAwait(false)) records.Add(row);
        return new(source.Schema.Fields, records, source.Collections);
    }
}
