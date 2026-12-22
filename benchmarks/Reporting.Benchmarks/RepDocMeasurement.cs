using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Reporting.Samples.CodeFirst.Reports;

namespace Reporting.Benchmarks;

internal static class RepDocMeasurement
{
    public static async Task RunAsync(string mode, int size, string? path, string? sourcePath = null, bool largeFixture = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        using var surface = new SkiaRenderingContext();
        var report = mode switch
        {
            "plain" or "rich" => await new ReportPaginator().PaginateAsync(RichTextMeasurement.CreateRequest(mode, size, surface)),
            "repeat" => RepeatPage(sourcePath ?? throw new ArgumentNullException(nameof(sourcePath)), size),
            "labels" => RecordLabels(size, surface),
            "sales" or "sales-rich" => await SalesWorkload.Build(size, mode == "sales-rich").PaginateAsync(),
            "container" => await ContainerDocument.CreateAsync(size, surface),
            _ => Record(mode, size, surface)
        };
        if (mode is "plain" or "rich")
        {
            RichTextMeasurement.VerifyOrders(report, mode, size);
        }
        var limits = FixtureLimits(largeFixture);
        using var file = TemporaryFile();
        long beforeSave = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        RenderedReportFile.SavePackage(report, file, limits);
        file.Flush();
        double saveMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long saveAllocated = GC.GetTotalAllocatedBytes(true) - beforeSave;
        if (path is not null)
        {
            file.Position = 0;
            using var copy = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            file.CopyTo(copy);
        }
        var expected = PortablePage(report.Pages[^1]);
        var openTimes = new List<double>();
        var times = new List<double>();
        var allocations = new List<long>();
        for (int i = 0; i <= 20; i++)
        {
            file.Position = 0;
            long before = GC.GetTotalAllocatedBytes(true);
            start = Stopwatch.GetTimestamp();
            using var package = RenderedReportFile.OpenPackage(file, limits with { MaxMaterializedBytes = 1 });
            double openMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var last = package.GetPage(package.PageCount - 1);
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            long allocated = GC.GetTotalAllocatedBytes(true) - before;
            if (last != expected) throw new InvalidDataException("Last page mismatch.");
            if (i == 0) continue;
            openTimes.Add(openMs);
            times.Add(ms);
            allocations.Add(allocated);
        }
        openTimes.Sort();
        times.Sort();
        allocations.Sort();
        file.Position = 0;
        using (var package = RenderedReportFile.OpenPackage(file, limits)) package.Validate();
        file.Position = 0;
        var randomAccess = MeasureRandomAccess(file, limits, report);
        file.Position = 0;
        using var archive = new ZipArchive(file, ZipArchiveMode.Read);
        var pages = archive.Entries.Where(e => e.FullName.StartsWith("pages/", StringComparison.Ordinal)).ToArray();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            mode,
            size,
            pages = pages.Length,
            saveMs,
            saveAllocated,
            openMedianMs = (openTimes[9] + openTimes[10]) / 2,
            randomAccess,
            bytes = file.Length,
            expanded = archive.Entries.Sum(e => e.Length),
            medianMs = (times[9] + times[10]) / 2,
            p95Ms = times[18],
            medianBytes = (allocations[9] + allocations[10]) / 2,
            p95Bytes = allocations[18],
            single = Compress(pages, pages.Length),
            perPage = Compress(pages, 1),
            block8 = Compress(pages, 8),
            block32 = Compress(pages, 32)
        }));
    }

    // Flow settings and temporary spreadsheet hints are not part of the portable contract.
    private static RenderedPage PortablePage(RenderedPage page)
    {
        var setup = page.PageSetup;
        return page with
        {
            PageSetup = new PhysicalPageSetup(setup.Paper, setup.Orientation, setup.Margins) { Watermark = setup.Watermark },
            Primitives = new(page.Primitives.Select(item => item is DrawTextPrimitive text
                ? text with { RowRole = null, ValueFormat = null, ValueCultureName = null }
                : item))
        };
    }

    private static object MeasureRandomAccess(Stream file, RepDocLimits limits, RenderedReport original)
    {
        using var package = RenderedReportFile.OpenPackage(file, limits with { MaxMaterializedBytes = 1 });
        var random = new Random(42);
        var durations = new double[100];
        var allocations = new long[durations.Length];
        for (int i = 0; i < durations.Length; i++)
        {
            int index = random.Next(package.PageCount);
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            var page = package.GetPage(index);
            durations[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            allocations[i] = GC.GetAllocatedBytesForCurrentThread() - before;
            if (page != PortablePage(original.Pages[index]))
                throw new InvalidDataException($"Unexpected content at page index {index}.");
        }
        Array.Sort(durations);
        Array.Sort(allocations);
        return new
        {
            medianMs = (durations[49] + durations[50]) / 2,
            p95Ms = durations[94],
            medianBytes = (allocations[49] + allocations[50]) / 2
        };
    }

    internal static RepDocLimits FixtureLimits(bool largeFixture) =>
        largeFixture ? new RepDocLimits { MaxExpandedBytes = 640 * 1024 * 1024 } : new RepDocLimits();

    private static RenderedReport RecordLabels(int sheets, SkiaRenderingContext surface)
    {
        using var recorder = new RecordingRenderingContext(surface);
        for (int sheet = 0; sheet < sheets; sheet++)
        {
            Sample36D_GroupedLabels.Draw(recorder, checked(sheet * 4 + 1));
        }
        return recorder.ToRenderedReport("Dispatch");
    }

    private static RenderedReport RepeatPage(string path, int count)
    {
        using var source = RenderedReportFile.OpenPackage(path);
        if (source.PageCount != 1)
            throw new InvalidDataException("The repeat benchmark requires a single-page document.");
        var template = source.GetPage(0);
        return new RenderedReport(source.Name, new(Enumerable.Range(1, count)
            .Select(number => template with { PageNumber = number })));
    }

    private static FileStream TemporaryFile() => new(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
        FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);

    private static long Compress(ZipArchiveEntry[] pages, int blockSize)
    {
        using var file = TemporaryFile();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var group in pages.Chunk(blockSize))
            {
                using var output = zip.CreateEntry(group[0].FullName, CompressionLevel.Optimal).Open();
                foreach (var entry in group)
                {
                    using var input = entry.Open();
                    input.CopyTo(output);
                }
            }
        }
        return file.Length;
    }

    private static RenderedReport Record(string mode, int count, SkiaRenderingContext surface)
    {
        var bounds = new Rectangle(Unit.Zero, Unit.Zero, 15.Mm(), 10.Mm());
        surface.BeginPage(new PhysicalPageSetup(new PaperSize("Logo", bounds.Width, bounds.Height)));
        surface.DrawRectangle(bounds, new PenStyle(Color.Red, 1.Pt()), new BrushStyle(Color.Blue));
        surface.EndPage();
        var logo = surface.GetPagePng(0);
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        for (int i = 0; i < count; i++)
        {
            recorder.BeginPage(mode == "receipt" ? new PhysicalPageSetup(PaperSize.Thermal80)
                : i % 2 == 0 ? PhysicalPageSetup.A4Portrait : new PhysicalPageSetup(PaperSize.A5, Orientation.Landscape));
            if (mode == "mixed") recorder.DrawImage(logo, bounds);
            recorder.DrawText($"Receipt {i + 1}", new Rectangle(1.Mm(), 12.Mm(), 50.Mm(), 6.Mm()), TextStyle.Default);
            recorder.EndPage();
        }
        return recorder.ToRenderedReport();
    }
}
