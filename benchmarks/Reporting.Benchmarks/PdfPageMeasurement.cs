using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;

namespace Reporting.Benchmarks;

internal static class PdfPageMeasurement
{
    public static async Task RunAsync(string mode, string input, string output, string? interval, bool largeFixture = false)
    {
        IReportExporter exporter = new SkiaPdfExporter(new() { CreationDate = DateTime.UnixEpoch, Profile = mode == "indexed-archive" ? PdfProfile.PdfA2b : PdfProfile.Standard });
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

        var durations = new Dictionary<string, double>();
        var counts = new Dictionary<string, int>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, subscriber) =>
            {
                if (instrument.Meter.Name == "OmniReport" &&
                    instrument.Name is "omnireport.pdf.duration" or "omnireport.repdoc.page.duration")
                {
                    subscriber.EnableMeasurementEvents(instrument);
                }
            }
        };
        listener.SetMeasurementEventCallback<double>((_, elapsed, tags, _) =>
        {
            var phase = (string)tags[0].Value!;
            durations[phase] = durations.GetValueOrDefault(phase) + elapsed;
            counts[phase] = counts.GetValueOrDefault(phase) + 1;
        });
        listener.Start();
        long allocated = GC.GetTotalAllocatedBytes(true);
        using var timer = new Timer(_ => Sample(), null, 0, 25);
        var clock = Stopwatch.StartNew();
        var limits = RepDocMeasurement.FixtureLimits(largeFixture) with { MaxMaterializedBytes = 1 };
        if (mode is "uncached" or "projected") limits = limits with { MaxPageCacheBytes = 0 };
        using var package = RenderedReportFile.OpenPackage(input, limits);
        PageRange? range = interval is null ? null : PageRange.Parse(interval);
        if (range?.To > package.PageCount) throw new ArgumentOutOfRangeException(nameof(interval));
        double firstWriteMs;
        using (var stream = new PdfMeasurementStream(output, clock))
        {
            if (mode == "projected")
            {
                if (range is not null) throw new ArgumentException("Use the complete projection.", nameof(interval));
                using var projection = RenderedReportFile.OpenPackage(input + ".projection", limits);
                using var metadata = projection.OpenPages();
                using var pages = package.OpenPages();
                var experiment = new PdfPreparationExperiment(metadata, pages);
                await ((IPageReportExporter)exporter).ExportPagesAsync(package.Name, experiment, stream);
            }
            else if (mode == "materialized")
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
            firstWriteMs = stream.FirstWriteMs;
        }

        clock.Stop();
        await timer.DisposeAsync();
        Sample();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            mode,
            counts,
            milliseconds = durations,
            pageCount = range?.Count ?? package.PageCount,
            firstWriteMs,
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
