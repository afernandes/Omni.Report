using System.Diagnostics;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;

namespace Reporting.Benchmarks;

internal static class RotationMeasurement
{
    internal static async Task RunAsync(int count, bool rotate)
    {
        await MeasureAsync(1000, rotate);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        await MeasureAsync(count, rotate);
    }

    private static async Task MeasureAsync(int count, bool rotate)
    {
        var report = Sample36_RotatedLabels.Build(count, rotate);
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        int pages = 0, rows = 0;
        double first = 0;
        long start = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        await foreach (var page in new ReportPaginator().StreamPagesAsync(request, CancellationToken.None))
        {
            if (++pages == 1) first = timer.Elapsed.TotalMilliseconds;
            foreach (var primitive in page.Primitives)
            {
                if (primitive is not DrawTextPrimitive text || !text.Text.StartsWith("SKU-", StringComparison.Ordinal)) continue;
                if (text.Style.Angle != (rotate ? rows % 4 * 90 : 0))
                {
                    throw new InvalidDataException($"Unexpected angle on label {rows + 1}.");
                }
                rows++;
            }
        }
        timer.Stop();
        long allocated = GC.GetTotalAllocatedBytes(true) - start;
        if (rows != count) throw new InvalidDataException($"Expected {count} labels, got {rows}.");
        using var process = Process.GetCurrentProcess();
        Console.WriteLine(FormattableString.Invariant(
            $"rotate={rotate} rows={rows} pages={pages} firstMs={first:F2} seconds={timer.Elapsed.TotalSeconds:F3} bytesPerRow={allocated / count} peakMiB={process.PeakWorkingSet64 / 1048576d:F1}"));
    }
}
