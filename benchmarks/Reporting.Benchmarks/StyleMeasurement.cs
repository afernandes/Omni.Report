using System.Diagnostics;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Styling;

namespace Reporting.Benchmarks;

internal static class StyleMeasurement
{
    internal static async Task RunAsync(int count, bool rules)
    {
        await MeasureAsync(1000, rules);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        await MeasureAsync(count, rules);
    }

    private static async Task MeasureAsync(int count, bool rules)
    {
        var catalog = new ReportThemeCatalog("Demo", [Sample35_Receivables.Theme("Ocean", "1", Color.Blue)]);
        var report = Sample35_Receivables.Build(count, rules).WithTheme(catalog, "Ocean", "1");
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        int pages = 0, rows = 0, red = 0, bold = 0;
        double first = 0;
        long start = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        await foreach (var page in new ReportPaginator().StreamPagesAsync(request, CancellationToken.None))
        {
            if (++pages == 1) first = timer.Elapsed.TotalMilliseconds;
            int texts = 0;
            foreach (var primitive in page.Primitives)
            {
                if (primitive is not DrawTextPrimitive text) continue;
                if (++texts <= 3 || texts % 3 != 0) continue;
                rows++;
                if (text.Style.ForeColor == Color.Red) red++;
                if (text.Style.Font.Style.HasFlag(FontStyle.Bold)) bold++;
            }
        }
        timer.Stop();
        long allocated = GC.GetTotalAllocatedBytes(true) - start;
        if (rows != count || red != (rules ? count / 4 : 0) || bold != (rules ? count / 3 : 0))
        {
            throw new InvalidDataException($"Rows={rows} red={red} bold={bold}");
        }
        using var process = Process.GetCurrentProcess();
        Console.WriteLine(FormattableString.Invariant(
            $"rules={rules} rows={rows} pages={pages} firstMs={first:F2} seconds={timer.Elapsed.TotalSeconds:F3} bytesPerRow={allocated / count} peakMiB={process.PeakWorkingSet64 / 1048576d:F1}"));
    }
}
