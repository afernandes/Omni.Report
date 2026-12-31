using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Reporting.Layout;

namespace Reporting.Benchmarks.DocumentReuse;

internal static class ReuseMeasurement
{
    // Only for the generated workload. Never apply these limits to user input.
    internal static readonly RepDocLimits Limits = new()
    {
        MaxPages = 30000,
        MaxMetadataBytes = 32 << 20,
        MaxExpandedBytes = 1500 << 20,
        MaxBytes = 512 << 20
    };

    internal static readonly PreparedReportOptions Storage = new() { MaxStorageBytes = 1500L << 20 };

    internal static async Task RunAsync(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args is not ["simple" or "grouped" or "labels" or "images" or "slow", var size, var repeat] ||
            !int.TryParse(size, out int count) || count is < 1 or > 1_000_000 ||
            !int.TryParse(repeat, out int runs) || runs is < 1 or > 100)
        {
            throw new ArgumentException("Expected --reuse <simple|grouped|labels|images|slow> <rows> <runs>.");
        }

        string scenario = args[0];
        var folder = Directory.CreateTempSubdirectory("reuse-");
        string path = Path.Combine(folder.FullName, "generated.repdoc");
        try
        {
            await MeasureAsync(scenario, Math.Min(count, 2000), 0, path);
            for (int run = 1; run <= runs; run++)
                await MeasureAsync(scenario, count, run, path);
        }
        finally
        {
            File.Delete(path);
            folder.Delete();
        }
    }

    private static async Task MeasureAsync(string scenario, int count, int run, string path)
    {
        var workload = new ReuseWorkload(scenario, count, 0);
        var streamed = new PageAudit(workload);
        var source = workload.Source;
        var paginator = new ReportPaginator();
        long allocated = GC.GetTotalAllocatedBytes(true);
        double streamFirstMs = 0;
        int rowsAtFirst = 0;
        var timer = Stopwatch.StartNew();
        await foreach (var page in paginator.StreamPagesAsync(workload.Request))
        {
            if (streamed.Pages == 0)
            {
                streamFirstMs = timer.Elapsed.TotalMilliseconds;
                rowsAtFirst = source.Rows;
            }
            streamed.Visit(page);
        }
        double streamMs = timer.Elapsed.TotalMilliseconds;
        streamed.Complete();

        timer.Restart();
        using var prepared = await paginator.PrepareAsync(workload.Request, Storage);
        var first = prepared.GetPage(0);
        double prepareFirstMs = timer.Elapsed.TotalMilliseconds;
        string expected = workload.Prefix + "1";
        PageAudit.Check(first, expected);
        long temporaryBytes = prepared.StorageBytes;
        int readsBeforeReuse = source.Reads;

        timer.Restart();
        var retained = prepared.GetPage(0);
        double retainedMs = timer.Elapsed.TotalMilliseconds;
        PageAudit.Check(retained, expected);
        timer.Restart();
        RenderedReportFile.SavePackage(prepared, path, Limits);
        double saveMs = timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        using var meter = new ReadMeter(path);
        using var document = RenderedReportFile.OpenPackage(meter, Limits);
        var reopened = document.GetPage(0);
        double reopenMs = timer.Elapsed.TotalMilliseconds;
        long firstBytes = meter.BytesRead;
        PageAudit.Check(reopened, expected);
        timer.Restart();
        var last = document.GetPage(document.PageCount - 1);
        double lastMs = timer.Elapsed.TotalMilliseconds;
        PageAudit.Check(last, workload.Prefix + count);

        timer.Restart();
        using (var warm = RenderedReportFile.OpenPackage(path, Limits))
        {
            var page = warm.GetPage(0);
            double warmMs = timer.Elapsed.TotalMilliseconds;
            PageAudit.Check(page, expected);

            long before = meter.BytesRead;
            timer.Restart();
            var audit = new PageAudit(workload);
            using (var pages = document.OpenPages())
            {
                foreach (var pageToCheck in pages)
                    audit.Visit(pageToCheck);
            }
            double scanMs = timer.Elapsed.TotalMilliseconds;
            audit.Complete();
            if (prepared.PageCount != streamed.Pages || audit.Pages != streamed.Pages || source.Rows != count * 2 ||
                source.Reads != readsBeforeReuse || source.Reads != 2)
            {
                throw new InvalidDataException("Unexpected page or source counts.");
            }

            if (run == 0) return;
            using var process = Process.GetCurrentProcess();
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                scenario,
                count,
                run,
                pages = audit.Pages,
                streamFirstMs,
                rowsAtFirst,
                streamMs,
                prepareFirstMs,
                retainedMs,
                saveMs,
                reopenMs,
                warmMs,
                lastMs,
                scanMs,
                temporaryBytes,
                packageBytes = meter.Length,
                expandedBytes = document.ExpandedBytes,
                firstBytes,
                scanBytes = meter.BytesRead - before,
                reads = source.Reads,
                reuseReads = source.Reads - readsBeforeReuse,
                allocatedBytes = GC.GetTotalAllocatedBytes(true) - allocated,
                peakBytes = process.PeakWorkingSet64
            }));
        }
    }
}
