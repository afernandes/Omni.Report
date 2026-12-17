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

    internal static PaginationRequest CreateRequest(string mode, int rows, SkiaRenderingContext surface)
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

        return new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            Measurer = surface
        };
    }

    private static async Task<object> MeasureAsync(string mode, int rows)
    {
        using var surface = new SkiaRenderingContext();
        var request = CreateRequest(mode, rows, surface);
        long before = GC.GetTotalAllocatedBytes(true);
        long start = Stopwatch.GetTimestamp();
        var document = await new ReportPaginator().PaginateAsync(request);
        double paginationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long paginationBytes = GC.GetTotalAllocatedBytes(true) - before;
        VerifyOrders(document, mode, rows);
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

    internal static void VerifyOrders(RenderedReport report, string mode, int size)
    {
        int id = 0;
        foreach (var order in report.Pages.SelectMany(page => page.Primitives).OfType<DrawTextPrimitive>())
        {
            id++;
            if (order.Text != $"Order {id} | {id * 1.25m:0.00}" ||
                (mode == "rich" && (order.Lines.Count != 1 || order.Lines[0].Fragments.Count < 2)))
            {
                throw new InvalidDataException($"Unexpected {mode} order at row {id}.");
            }
        }
        if (id != size) throw new InvalidDataException($"Expected {size} orders, got {id}.");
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
