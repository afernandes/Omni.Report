using System.Diagnostics;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;

namespace Reporting.Benchmarks;

internal static class LabelMeasurement
{
    internal static async Task RunAsync(ILabelExample example, int count, string grid = "auto")
    {
        await MeasureAsync(example, 100, false, grid);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        await MeasureAsync(example, count, true, grid);
    }

    private static async Task MeasureAsync(ILabelExample example, int count, bool publish, string grid)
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
            $"sample={example.Number} grid={grid} labels={pages} firstMs={first:F2} seconds={timer.Elapsed.TotalSeconds:F3} peakMiB={process.PeakWorkingSet64 / 1048576d:F1} bytesPerLabel={allocated / count} diagnostics={diagnostics} rectangles={rectangles}"));
    }
}
