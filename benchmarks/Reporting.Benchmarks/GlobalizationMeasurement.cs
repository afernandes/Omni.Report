using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Reporting.CodeFirst;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Layout.Primitives;

namespace Reporting.Benchmarks;

internal static class GlobalizationMeasurement
{
    private const string Key = "line";
    private const string Original = "Line {0}";
    private const string Translation = "Item {0}";
    private const int WarmupRows = 2000;

    internal static async Task RunAsync(string mode, int count)
    {
        await MeasureAsync(mode, WarmupRows, false);
        await MeasureAsync(mode, count, true);
    }

    private static async Task MeasureAsync(string mode, int count, bool publish)
    {
        int consumed = 0, calls = 0, hits = 0;
        var rows = Enumerable.Range(1, count).Select(id =>
        {
            Interlocked.Increment(ref consumed);
            return new { Id = id };
        });

        var builder = ReportBuilder.Create("Sales").Language("en-US")
            .DataSource("Sales", rows).DetailDataSet("Sales");
        if (mode != "baseline") builder.Message(Key, Original);
        if (mode == "embedded") builder.Translate("pt-BR", Key, Original, Translation);
        var report = builder.Detail(band => band.Height(6)
            .Text(mode == "baseline" ? "Item {Fields.Id}" : "Tr('line', Fields.Id)")
            .Id("row").Bounds(0, 0, 100, 6)).Build();

        string? Lookup(string key, CultureInfo language)
        {
            Interlocked.Increment(ref calls);
            if (key != Key || language.Name != "pt-BR") return null;
            Interlocked.Increment(ref hits);
            return Translation;
        }

        var request = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            Language = mode == "baseline" ? null : new ReportLanguage("pt-BR")
            {
                Lookup = mode == "external" ? Lookup : null
            }
        };
        using var process = Process.GetCurrentProcess();
        int pages = 0, items = 0, readAtFirst = 0;
        double firstMs = 0;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long allocated = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        await foreach (var page in new ReportPaginator().StreamPagesAsync(request))
        {
            if (++pages == 1)
            {
                firstMs = timer.Elapsed.TotalMilliseconds;
                readAtFirst = Volatile.Read(ref consumed);
            }
            foreach (var primitive in page.Primitives)
            {
                if (primitive is not DrawTextPrimitive { SourceElementId: "row" } line) continue;
                if (!line.Text.StartsWith("Item ", StringComparison.Ordinal) ||
                    !int.TryParse(line.Text.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out int id) ||
                    id != ++items)
                {
                    throw new InvalidDataException($"Unexpected row '{line.Text}' after {items}.");
                }
            }
        }
        timer.Stop();
        var bytes = GC.GetTotalAllocatedBytes(true) - allocated;
        process.Refresh();
        if (items != count || consumed != count || (count > 1000 && readAtFirst >= count) ||
            hits != (mode == "external" ? 1 : 0))
        {
            throw new InvalidDataException($"Unexpected execution: {items} items, {consumed} read, {readAtFirst} at first page, {hits} hits.");
        }
        if (!publish) return;
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            mode,
            count,
            pages,
            readAtFirst,
            firstMs,
            seconds = timer.Elapsed.TotalSeconds,
            peakBytes = process.PeakWorkingSet64,
            allocatedBytes = bytes,
            calls,
            hits,
            warmupRows = WarmupRows,
            runtime = Environment.Version.ToString(),
            processors = Environment.ProcessorCount
        }));
    }
}
