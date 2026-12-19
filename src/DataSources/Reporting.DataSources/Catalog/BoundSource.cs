using System.Runtime.CompilerServices;
using Reporting.Data;

namespace Reporting.DataSources;

internal sealed class BoundSource(DataSourceDefinition definition, SourceCatalog? catalog,
    IReadOnlyDictionary<string, object?> parameters, int? limit) : IReportDataSource
{
    public string Name => definition.Name;
    public IReportRecordSchema Schema { get; } = new ReportRecordSchema(
        definition.Fields.Select(field => new ReportField(field.Name, field.FieldType ?? typeof(string))));

    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var binding = definition.Binding!;
        if (catalog is null) throw new InvalidOperationException($"Missing source catalog for '{Name}'.");
        var operation = limit.HasValue ? SourceOperation.Sample : SourceOperation.Execute;
        var entry = catalog.Require(binding, operation);
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (limit.HasValue) timer.CancelAfter(catalog.Timeout);
        var token = timer.Token;
        var request = catalog.Request(entry, binding, parameters, operation, limit);
        var source = await entry.Open(request, token);
        var count = 0;
        await foreach (var row in source.ReadAsync(token).WithCancellation(token))
        {
            token.ThrowIfCancellationRequested();
            if (count == 0 && binding.DelimitedText is not null)
            {
                foreach (var field in Schema.Fields)
                {
                    if (row.Schema.IndexOf(binding.Paths.GetValueOrDefault(field.Name, field.Name)) < 0)
                        throw new InvalidOperationException($"Missing column for '{field.Name}'. Refresh the source schema.");
                }
            }
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in Schema.Fields)
            {
                var path = binding.Paths.GetValueOrDefault(field.Name, field.Name);
                values.Add(field.Name, SourceCatalog.ConvertValue(row[path], field.Type, field.Name, binding.Culture));
            }
            yield return new DictionaryRecord(Schema, values);
            if (++count == limit) yield break;
        }
    }
}
