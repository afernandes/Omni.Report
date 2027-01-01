using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using Reporting.Layout;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;

namespace Reporting.Benchmarks;

internal static class PageFormMeasurement
{
    public static void Run()
    {
        using var metrics = new SkiaRenderingContext();
        var source = Sample43_DeliveryForms.Record(metrics);
        Console.WriteLine("pages,form,bytes,resources,resourceBytes,saveMs,openMs,lastPageMs,allocatedBytes");
        foreach (int count in new[] { 1, 100, 1000 })
        {
            foreach (bool include in new[] { false, true })
            {
                var pages = Enumerable.Range(1, count).Select(number =>
                {
                    var page = source.Pages[(number - 1) % source.PageCount];
                    var setup = include ? page.PageSetup : page.PageSetup with { Form = null };
                    return page with { PageNumber = number, PageSetup = setup };
                });
                var report = new RenderedReport(source.Name, new(pages));
                Measure(report, include, false);
                for (int i = 0; i < 3; i++) Measure(report, include, true);
            }
        }
    }

    private static void Measure(RenderedReport report, bool include, bool publish)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        using var buffer = new MemoryStream();
        var watch = Stopwatch.StartNew();
        RenderedReportFile.Save(report, buffer);
        double save = watch.Elapsed.TotalMilliseconds;
        buffer.Position = 0;
        watch.Restart();
        using var package = RenderedReportFile.OpenPackage(buffer);
        double open = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        using var reader = package.OpenPages([report.PageCount - 1]);
        var page = reader[0];
        double read = watch.Elapsed.TotalMilliseconds;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (page.PageNumber != report.PageCount || page.HasPageForm != include)
            throw new InvalidDataException("Unexpected final page.");

        using var zip = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true);
        var resources = zip.Entries.Where(e => e.FullName.StartsWith("wm/", StringComparison.Ordinal)).ToArray();
        long bytes = resources.Sum(e => e.Length);
        if (resources.Length != (include ? 1 : 0) || bytes != (page.PageSetup.Form?.Data.Count ?? 0))
            throw new InvalidDataException("Unexpected resource duplication.");
        if (publish)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{report.PageCount},{include},{buffer.Length},{resources.Length},{bytes},{save:F3},{open:F3},{read:F3},{allocated}"));
        }
    }
}
