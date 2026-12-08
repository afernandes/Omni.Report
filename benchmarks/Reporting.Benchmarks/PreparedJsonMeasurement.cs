using System.Diagnostics;
using System.Text.Json;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Json;

namespace Reporting.Benchmarks;

internal static class PreparedJsonMeasurement
{
    public static async Task RunAsync(string mode, int pageCount)
    {
        const int rowsPerPage = 20;
        var rows = Enumerable.Range(1, checked(pageCount * rowsPerPage))
            .Select(id => new { Id = id, Description = $"Order {id:D6}" });
        var report = ReportBuilder.Create("Orders").Page(p => p.A4().Portrait().Margins(15))
            .DataSource("Orders", rows)
            .DetailDataSet("Orders")
            .Detail(d => d.Height(13)
                .Text("{Fields.Id}").At(0, 0).Size(30, 5)
                .Text("{Fields.Description}").At(35, 0).Size(90, 5))
            .Build();
        using var prepared = await new ReportPaginator().PrepareAsync(new()
        {
            Definition = report.Definition,
            DataSources = report.DataSources
        });
        if (prepared.PageCount != pageCount)
        {
            throw new InvalidOperationException($"Expected {pageCount} pages, got {prepared.PageCount}.");
        }

        var exporter = new JsonExporter();
        await exporter.ExportAsync(prepared, Stream.Null, PageRange.Single(1));
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long baseline = GC.GetTotalMemory(true);
        long peak = baseline;
        var gate = new object();
        void Sample()
        {
            lock (gate) peak = Math.Max(peak, GC.GetTotalMemory(false));
        }

        using var output = new MeasuredHashStream();
        using var sampler = new Timer(_ => Sample(), null, 0, 2);
        long start = Stopwatch.GetTimestamp();
        if (mode == "snapshot")
        {
            await exporter.ExportAsync(prepared.ToRenderedReport(), output);
        }
        else
        {
            await exporter.ExportAsync(prepared, output);
        }
        var elapsed = Stopwatch.GetElapsedTime(start);
        await sampler.DisposeAsync();
        Sample();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            mode,
            pageCount,
            firstWriteMs = Stopwatch.GetElapsedTime(start, output.FirstWrite).TotalMilliseconds,
            totalMs = elapsed.TotalMilliseconds,
            peakManagedMiB = peak / 1048576d,
            baselineManagedMiB = baseline / 1048576d,
            bytes = output.BytesWritten,
            sha256 = output.GetDigest()
        }));
    }
}
