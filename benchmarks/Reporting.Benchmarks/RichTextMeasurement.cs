using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output.Excel;
using Reporting.Output.Pdf;
using Reporting.Rendering.Skia;
using Reporting.Styling;

namespace Reporting.Benchmarks;

/// <summary>Run one size and mode per process. Both modes must produce the same visible text.</summary>
internal static class RichTextMeasurement
{
    public static async Task RunAsync(string mode, int rows)
    {
        if (rows is not (1_000 or 10_000 or 100_000))
        {
            throw new ArgumentOutOfRangeException(nameof(rows), "Choose 1000, 10000 or 100000 rows.");
        }
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
        await MeasureAsync(mode, 200);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Console.WriteLine(JsonSerializer.Serialize(await MeasureAsync(mode, rows)));
    }

    private static async Task<object> MeasureAsync(string mode, int rows)
    {
        var data = Enumerable.Range(1, rows).Select(id => new { Id = id, Amount = id * 1.25m }).ToArray();
        var report = ReportBuilder.Create("Orders")
            .Page(p => p.A4().Portrait().Margins(15))
            .DataSource("Orders", data)
            .DetailDataSet("Orders")
            .Detail(d =>
            {
                d.Height(6);
                if (mode == "plain")
                {
                    d.Text("Order {Fields.Id} | {Fields.Amount:0.00}");
                }
                else
                {
                    d.Text(t => t.Literal("Order ").Expression("Fields.Id", r => r.Bold())
                        .Literal(" | ").Expression("Fields.Amount", r => r.Color(Color.Blue).Format("0.00")));
                }
                d.At(0, 0).Size(150, 6).Font("Arial", 10);
            }).Build();

        using var surface = new SkiaRenderingContext();
        var request = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            Measurer = surface
        };
        long before = GC.GetTotalAllocatedBytes(true);
        long start = Stopwatch.GetTimestamp();
        var document = await new ReportPaginator().PaginateAsync(request);
        double paginationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long paginationBytes = GC.GetTotalAllocatedBytes(true) - before;
        int index = 0;
        foreach (var item in document.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>())
        {
            var row = data[index++];
            if (item.Text != $"Order {row.Id} | {row.Amount:0.00}" ||
                (mode == "rich" && item.Lines.Count != 1))
            {
                throw new InvalidOperationException($"Unexpected output at row {index}: {item.Text}");
            }
        }
        if (index != rows) throw new InvalidOperationException("Row count changed.");
        var repdoc = Write(stream => RenderedReportFile.Save(document, stream));
        var pdf = Write(stream => new SkiaPdfExporter().Export(document, stream));
        var xlsx = Write(stream => new ExcelExporter().Export(document, stream));
        using var process = Process.GetCurrentProcess();
        return new
        {
            mode,
            rows,
            pages = document.PageCount,
            paginationMs,
            paginationBytes,
            repdoc,
            pdf,
            xlsx,
            peakWorkingSetBytes = process.PeakWorkingSet64
        };
    }

    private static object Write(Action<Stream> write)
    {
        using var file = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
        long before = GC.GetTotalAllocatedBytes(true);
        long start = Stopwatch.GetTimestamp();
        write(file);
        file.Flush();
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long allocatedBytes = GC.GetTotalAllocatedBytes(true) - before;
        if (file.Length == 0) throw new InvalidOperationException("Empty output.");
        return new { ms, allocatedBytes, bytes = file.Length };
    }
}
