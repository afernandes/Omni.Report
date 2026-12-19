using Reporting.DataSources;
using Reporting.DataSources.Enumerable;

namespace Reporting.Samples.BlazorServer;

/// <summary>Host extension with separate schema discovery and data reads. No Designer dependency.</summary>
internal static class InventoryProvider
{
    private static readonly ReportField[] Fields =
    [
        new("Sku", typeof(string)),
        new("Product", typeof(string)),
        new("Quantity", typeof(long)),
        new("Cost", typeof(decimal))
    ];

    internal static CatalogSource Register() => new("warehouse", "demo.inventory", "Inventory", _ => true, ReadAsync)
    {
        Inspect = (_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new SourceSnapshot(Fields, [], []));
        }
    };

    private static async ValueTask<IReportDataSource> ReadAsync(SourceRequest request, CancellationToken token)
    {
        // Simulate a remote warehouse to make cancellation observable during sampling.
        if (request.Operation == SourceOperation.Sample) await Task.Delay(800, token);
        token.ThrowIfCancellationRequested();
        var rows = new[]
        {
            new { Sku = "001", Product = "Notebook", Quantity = 8L, Cost = 14.95m },
            new { Sku = "002", Product = "Pencil", Quantity = 20L, Cost = 1.25m }
        };
        return Create(rows.Take(request.RowLimit ?? rows.Length));
    }

    private static IReportDataSource Create<T>(IEnumerable<T> rows) => new EnumerableDataSource<T>("Inventory", rows);
}
