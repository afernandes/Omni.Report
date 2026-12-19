using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Csv;
using Reporting.DataSources.Enumerable;
using Reporting.DataSources.Json;
using Reporting.DataSources.WebService;
using Reporting.DataSources.Xml;

namespace Reporting.Benchmarks;

internal static class SourceMeasurement
{
    public static async Task RunAsync()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.WriteLine("provider,mode,rows,first_ms,total_ms,allocated_mib,first_bytes,read_bytes,amount");
        await RunBatchAsync(100, false);
        await RunBatchAsync(100_000, true);
    }

    private static async Task RunBatchAsync(int size, bool print)
    {
        using var server = new MeasurementServer();
        using var endpoint = new HttpReportEndpoint(server.Origin, IPAddress.Loopback, true);
        var items = Enumerable.Range(1, size).Select(id => new { Id = id, Amount = 12.50m });
        var json = Encoding.UTF8.GetBytes("[" + string.Join(',', items.Select(x => $"{{\"Id\":{x.Id},\"Amount\":12.50}}")) + "]");
        var xml = Encoding.UTF8.GetBytes("<r>" + string.Concat(items.Select(x => $"<i><Id>{x.Id}</Id><Amount>12.50</Amount></i>")) + "</r>");
        var csv = Encoding.UTF8.GetBytes("Id,Amount\n" + string.Concat(items.Select(x => $"{x.Id},12.50\n")));
        MeasuredInput? input = null;
        ValueTask<Stream> Open(byte[] payload) => ValueTask.FromResult<Stream>(input = new MeasuredInput(payload));
        static IReportDataSource Source<T>(IEnumerable<T> rows) => new EnumerableDataSource<T>("Items", rows);
        CatalogSource[] entries =
        [
            CatalogSource.Application("items", "Items", _ => true,
                [new("Id", typeof(int)), new("Amount", typeof(decimal))], (_, _) => ValueTask.FromResult(Source(items))),
            CsvResource.Create("items", "Items", _ => true, _ => Open(csv)),
            JsonResource.Create("items", "Items", _ => true, _ => Open(json)),
            XmlResource.Create("items", "Items", _ => true, _ => Open(xml), "r/i"),
            HttpResource.Create("items", "Items", _ => true, endpoint, "items", WebServiceResponseFormat.Json),
            HttpResource.Create("items", "Items", _ => true, endpoint, "items", WebServiceResponseFormat.Xml, "r/i")
        ];
        foreach (var entry in entries)
        {
            foreach (var mode in new[] { "sample", "cancel", "full" })
            {
                var definition = new DataSourceDefinition("Items", Fields: new(new[]
                {
                    new DataField("Id", typeof(long)), new DataField("Amount", typeof(decimal))
                }))
                { Binding = entry.Bind() };
                var registry = new DataSourceRegistry { Catalog = new([entry]) };
                if (mode == "sample") registry = new PreviewDataSession(50).Wrap(registry);
                var source = registry.Resolve([definition], new Dictionary<string, object?>()).Get("Items");
                input = null;
                var payload = entry.Provider switch { "http-json" => json, "http-xml" => xml, _ => null };
                var sending = payload is null ? Task.CompletedTask : server.ServeAsync(payload, entry.Provider[5..]);
                var count = 0;
                var amount = 0m;
                var first = 0d;
                long firstBytes = 0, readBytes = 0;
                using var cancel = new CancellationTokenSource();
                var start = GC.GetTotalAllocatedBytes(true);
                var watch = Stopwatch.StartNew();
                try
                {
                    await foreach (var row in source.ReadAsync(cancel.Token))
                    {
                        readBytes = input?.BytesRead ?? payload?.Length ?? 0;
                        if (++count == 1)
                        {
                            first = watch.Elapsed.TotalMilliseconds;
                            firstBytes = readBytes;
                        }
                        if ((long)row["Id"]! != count) throw new InvalidOperationException("Unexpected row order.");
                        amount += (decimal)row["Amount"]!;
                        if (mode == "cancel") cancel.Cancel();
                    }
                    if (mode == "cancel") throw new InvalidOperationException("Missing cancellation.");
                }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
                watch.Stop();
                var allocated = (GC.GetTotalAllocatedBytes(true) - start) / 1048576d;
                await sending;
                var expected = mode switch { "sample" => 50, "cancel" => 1, _ => size };
                if (count != expected || amount != expected * 12.50m || input?.CanRead == true)
                    throw new InvalidOperationException($"Invalid {entry.Provider} result.");
                if (print)
                {
                    Console.WriteLine($"{entry.Provider},{mode},{count},{first:F2},{watch.Elapsed.TotalMilliseconds:F2},{allocated:F2},{firstBytes},{readBytes},{amount}");
                }
            }
        }
    }
}
