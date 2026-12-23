using System.Diagnostics;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;

namespace Reporting.Benchmarks;

internal static class Gs1Measurement
{
    internal static async Task RunAsync(string number, int count)
    {
        var example = Gs1LabelExample.All.Single(item => item.Number == number);
        await MeasureAsync(example, 100, false);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        await MeasureAsync(example, count, true);
    }

    private static async Task MeasureAsync(Gs1LabelExample example, int count, bool publish)
    {
        int pages = 0, diagnostics = -1;
        double first = 0;
        long start = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        var report = example.Build(count);
        var request = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            DigitalLink = report.DigitalLink
        };
        var paginator = new ReportPaginator();
        long rectangles = 0;
        await foreach (var page in paginator.StreamPagesWithDiagnosticsAsync(request, items => diagnostics = items.Count))
        {
            if (++pages == 1) first = timer.Elapsed.TotalMilliseconds;
            var reference = page.Primitives.OfType<DrawTextPrimitive>().FirstOrDefault(t => t.Text.StartsWith("REF ", StringComparison.Ordinal));
            if (reference?.Text != FormattableString.Invariant($"REF {pages:D6}"))
                throw new InvalidDataException($"Unexpected label at page {pages}.");
            int bars = page.Primitives.OfType<DrawRectanglePrimitive>().Count();
            if (bars == 0) throw new InvalidDataException("Missing symbol.");
            rectangles += bars;
        }
        timer.Stop();
        long allocated = GC.GetTotalAllocatedBytes(true) - start;
        if (pages != count || diagnostics != 0)
            throw new InvalidDataException($"Expected {count} labels, got {pages} with {diagnostics} diagnostics.");
        if (!publish) return;
        using var process = Process.GetCurrentProcess();
        Console.WriteLine(FormattableString.Invariant(
            $"sample={example.Number} labels={pages} firstMs={first:F2} seconds={timer.Elapsed.TotalSeconds:F3} peakMiB={process.PeakWorkingSet64 / 1048576d:F1} bytesPerLabel={allocated / count} diagnostics={diagnostics} rectangles={rectangles}"));
    }
}
