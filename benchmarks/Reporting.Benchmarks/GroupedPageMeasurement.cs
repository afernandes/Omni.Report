using System.Diagnostics;
using Reporting.Bands;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;

namespace Reporting.Benchmarks;

internal static class GroupedPageMeasurement
{
    internal static async Task RunAsync(string mode, int count, int groupSize)
    {
        int consumed = 0;
        var rows = Enumerable.Range(1, count).Select(id =>
        {
            Interlocked.Increment(ref consumed);
            return new { Id = id, Store = (id - 1) / groupSize, Amount = 1m };
        });
        var registry = new DataSourceRegistry();
        Register(registry, rows);
        var definition = ReportDefinition.Empty("Sales") with
        {
            Detail = new DetailBand(6.Mm(), new([Text("Item {Fields.Id}")]), DataSetName: "Sales"),
            DataSources = new([new DataSourceDefinition("Sales")]),
            Groups = new([new GroupBand("Store", "Fields.Store",
                Header: new ReportBand(BandKind.GroupHeader, 6.Mm(), new([Text("Store {Fields.Store}")])),
                Footer: new ReportBand(BandKind.GroupFooter, 6.Mm(), new([Text("{Sum(Fields.Amount, 'Group'):F0}")])),
                RepeatHeaderOnNewPage: true)])
        };
        var request = new PaginationRequest
        {
            Definition = definition,
            DataSources = registry,
            OrderedGroupFields = mode == "snapshot" ? [] : ["Store"]
        };

        using var process = Process.GetCurrentProcess();
        int pages = 0, items = 0, subtotalRows = 0, readAtFirst = 0;
        double firstMs = 0;
        long allocated = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        using var cancellation = new CancellationTokenSource();
        var shutdown = new Stopwatch();
        await foreach (var page in new ReportPaginator().StreamPagesAsync(request, cancellation.Token))
        {
            if (++pages == 1)
            {
                firstMs = timer.Elapsed.TotalMilliseconds;
                readAtFirst = Volatile.Read(ref consumed);
                if (mode == "cancel")
                {
                    shutdown.Start();
                    await cancellation.CancelAsync();
                    break;
                }
            }
            foreach (var primitive in page.Primitives.OfType<DrawTextPrimitive>())
            {
                var text = primitive.Text;
                if (text.StartsWith("Store ", StringComparison.Ordinal)) continue;
                if (text.StartsWith("Item ", StringComparison.Ordinal))
                {
                    if (int.Parse(text.AsSpan(5)) != ++items) throw new InvalidDataException("Unexpected detail order.");
                    continue;
                }
                int expected = Math.Min(groupSize, count - subtotalRows);
                if (expected <= 0 || int.Parse(text) != expected || items != subtotalRows + expected)
                {
                    throw new InvalidDataException("Incorrect group subtotal.");
                }
                subtotalRows += expected;
            }
        }
        shutdown.Stop();
        timer.Stop();
        if (mode == "cancel")
        {
            if (pages != 1 || (count > 200 && consumed == count)) throw new InvalidDataException("Expected early cancellation.");
            Console.WriteLine(FormattableString.Invariant(
                $"cancel rows={count} read={readAtFirst} finalRead={consumed} shutdownMs={shutdown.Elapsed.TotalMilliseconds:F2}"));
            return;
        }
        if (items != count || subtotalRows != count || consumed != count || (mode == "stream" && count > 200 && readAtFirst == count))
        {
            throw new InvalidDataException("Incomplete report or unexpected source buffering.");
        }
        process.Refresh();
        Console.WriteLine(FormattableString.Invariant(
            $"{mode} rows={count} group={groupSize} pages={pages} firstMs={firstMs:F1} read={readAtFirst} seconds={timer.Elapsed.TotalSeconds:F2} peakMiB={process.PeakWorkingSet64 / 1048576d:F1} allocatedMiB={(GC.GetTotalAllocatedBytes(true) - allocated) / 1048576d:F1}"));
    }

    private static void Register<T>(DataSourceRegistry registry, IEnumerable<T> rows)
        => registry.Register(new EnumerableDataSource<T>("Sales", rows));

    private static TextBoxElement Text(string expression) => new()
    {
        Expression = expression,
        Bounds = new(0.Mm(), 0.Mm(), 100.Mm(), 6.Mm())
    };
}
