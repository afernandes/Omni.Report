using System.Diagnostics;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Paper;

namespace Reporting.Benchmarks;

internal static class WatermarkMeasurement
{
    internal static async Task RunAsync(int count, string mode)
    {
        await MeasureAsync(1000, mode, false);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        await MeasureAsync(count, mode, true);
    }

    private static async Task MeasureAsync(int count, string mode, bool log)
    {
        bool useStorage = mode == "stored";
        if (useStorage) mode = "total";
        int read = 0;
        var rows = Enumerable.Range(1, count).Select(i => new { Id = i, Sequence = ++read });
        var mark = new PageWatermark { Text = new WatermarkText("COPY") };
        var builder = ReportBuilder.Create("Pages").DataSource("Rows", rows).DetailDataSet("Rows")
            .Detail(b => b.Height(7).Text("Fields.Id").Bounds(0, 0, 40, 6));
        if (mode == "fixed")
        {
            builder.Page(p => p.Watermark(mark));
        }
        else
        {
            builder.Watermarks(w => w.Add(new NamedWatermark("Copy", mark)
            {
                TextExpression = mode == "total" ? "Page.Total" : null
            }).Apply("Copy", mode switch
            {
                "even" => WatermarkPages.Even,
                "last" => WatermarkPages.Last,
                _ => WatermarkPages.All
            }));
        }
        var report = builder.Build();
        var request = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            WatermarkStorage = useStorage ? new PreparedReportOptions() : null
        };
        int pages = 0, marked = 0, firstRead = 0, lastMarked = 0;
        double first = 0;
        string? total = null;
        var timer = Stopwatch.StartNew();
        await foreach (var page in new ReportPaginator().StreamPagesAsync(request, CancellationToken.None))
        {
            if (++pages == 1)
            {
                first = timer.Elapsed.TotalMilliseconds;
                firstRead = Volatile.Read(ref read);
            }
            if (page.PageSetup.Watermark?.Text is not { } text) continue;
            marked++;
            lastMarked = pages;
            if (mode == "even" && pages % 2 != 0) throw new InvalidDataException("Unexpected odd page.");
            if (mode == "total") total ??= text.Value;
            if (total is not null && total != text.Value) throw new InvalidDataException("Inconsistent page total.");
        }
        timer.Stop();
        if (read != count || marked != (mode == "last" ? 1 : mode == "even" ? pages / 2 : pages)
            || mode == "last" && lastMarked != pages || mode == "total" && total != pages.ToString())
        {
            throw new InvalidDataException($"Rows={read}, pages={pages}, marks={marked}, total={total}");
        }
        using var process = Process.GetCurrentProcess();
        if (log)
        {
            long peak = process.PeakWorkingSet64;
            int streamReads = read;
            read = 0;
            // Prepare a fresh run so package I/O does not inflate the streaming measurements.
            using var prepared = await new ReportPaginator().PrepareAsync(request, new PreparedReportOptions
            {
                MaxStorageBytes = 2L * 1024 * 1024 * 1024
            });
            if (read != count || prepared.PageCount != pages)
            {
                throw new InvalidDataException("Preparation changed the number of rows or pages.");
            }
            using var file = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
                FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
            RenderedReportFile.SavePackage(prepared, file, new RepDocLimits
            {
                MaxPages = 65531,
                MaxBytes = 256 * 1024 * 1024,
                MaxExpandedBytes = int.MaxValue
            });
            Console.WriteLine(FormattableString.Invariant(
                $"{mode} stored={useStorage} rows={streamReads} pages={pages} marks={marked} firstMs={first:F2} firstRead={firstRead} seconds={timer.Elapsed.TotalSeconds:F3} peakMiB={peak / 1048576d:F1} repdocBytes={file.Length}"));
        }
    }
}
