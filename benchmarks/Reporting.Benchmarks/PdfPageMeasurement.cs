using System.Diagnostics;
using System.Text.Json;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;

namespace Reporting.Benchmarks;

internal static class PdfPageMeasurement
{
    public static async Task RunAsync(string mode, string input, string output, string? interval, bool largeFixture = false)
    {
        IReportExporter exporter = new SkiaPdfExporter(new() { CreationDate = DateTime.UnixEpoch });
        using var process = Process.GetCurrentProcess();
        long peakManaged = 0;
        long peakPrivate = 0;
        long peakOutsideGc = 0;

        void Sample()
        {
            lock (process)
            {
                process.Refresh();
                long privateBytes = process.PrivateMemorySize64;
                peakPrivate = Math.Max(peakPrivate, privateBytes);
                peakManaged = Math.Max(peakManaged, GC.GetTotalMemory(false));
                // Includes runtime and allocator overhead, not just Skia.
                peakOutsideGc = Math.Max(peakOutsideGc, privateBytes - GC.GetGCMemoryInfo().TotalCommittedBytes);
            }
        }

        long allocated = GC.GetTotalAllocatedBytes(true);
        using var timer = new Timer(_ => Sample(), null, 0, 25);
        var clock = Stopwatch.StartNew();
        using var package = RenderedReportFile.OpenPackage(input,
            RepDocMeasurement.FixtureLimits(largeFixture) with { MaxMaterializedBytes = 1 });
        PageRange? range = interval is null ? null : PageRange.Parse(interval);
        if (range?.To > package.PageCount) throw new ArgumentOutOfRangeException(nameof(interval));
        using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
        {
            if (mode == "materialized")
            {
                // Reproduce the original exporter adapter for a controlled comparison.
                using var pages = package.OpenPages(range is { } r ? Enumerable.Range(r.From - 1, r.Count) : null);
                var report = new RenderedReport(package.Name, new(pages)) { Diagnostics = package.Diagnostics };
                await exporter.ExportAsync(report, stream);
            }
            else
            {
                if (exporter is not IPageReportExporter)
                    throw new InvalidOperationException("The PDF exporter must support indexed pages.");
                await exporter.ExportAsync(package, stream, range);
            }
        }

        clock.Stop();
        await timer.DisposeAsync();
        Sample();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            mode,
            pageCount = range?.Count ?? package.PageCount,
            clock.ElapsedMilliseconds,
            peakManaged,
            peakPrivate,
            peakOutsideGc,
            process.PeakWorkingSet64,
            allocatedBytes = GC.GetTotalAllocatedBytes(true) - allocated,
            pdfBytes = new FileInfo(output).Length
        }));
    }
}
