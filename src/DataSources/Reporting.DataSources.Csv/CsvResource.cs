using Reporting.Data;

namespace Reporting.DataSources.Csv;

/// <summary>Creates a host-owned CSV source or reads an ephemeral file supplied by the author.</summary>
public sealed class CsvResource : IDelimitedTextReader
{
    /// <summary>Creates a logical resource. Each authorized read requests and disposes a fresh stream.</summary>
    public static CatalogSource Create(string id, string title, Func<SourceOperation, bool> authorize,
        Func<CancellationToken, ValueTask<Stream>> open, DelimitedTextOptions? options = null, string culture = "")
        => new("csv", id, title, authorize, (request, _) =>
            ValueTask.FromResult<IReportDataSource>(new CsvDataSource(open, request.DelimitedText ?? options ?? new(),
                request.Culture, request.RowLimit, request.ByteLimit, ownsStream: true)))
        {
            SampleFormat = SourceSampleFormat.Delimited,
            DelimitedText = options ?? new(),
            Culture = culture
        };

    /// <inheritdoc />
    public async Task<SourceSnapshot> SampleAsync(Stream stream, DelimitedTextOptions options, string culture,
        int rows, int bytes, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes);
        var source = new CsvDataSource(_ => ValueTask.FromResult(stream), options, culture, rows, bytes, ownsStream: false);
        var records = new List<IReportRecord>();
        await foreach (var row in source.ReadAsync(cancellationToken).ConfigureAwait(false)) records.Add(row);
        return new(source.Schema.Fields, records, []);
    }
}
