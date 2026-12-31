using System.Diagnostics;
using System.Text.Json;
using Reporting.Layout;

namespace Reporting.Benchmarks.DocumentReuse;

/// <summary>Separates simultaneous first-page reads from fixture generation and database work.</summary>
internal static class ReuseReaders
{
    internal static async Task RunAsync(string[] args)
    {
        if (args is not [var size, var repeat] || !int.TryParse(size, out int count) || count is < 1 or > 1000000 ||
            !int.TryParse(repeat, out int runs) || runs is < 1 or > 100)
        {
            throw new ArgumentException("Expected --reuse-readers <rows> <runs>.");
        }

        var folder = Directory.CreateTempSubdirectory("readers-");
        string[] paths = Enumerable.Range(0, 16).Select(i => Path.Combine(folder.FullName, $"{i}.repdoc")).ToArray();
        try
        {
            using var retained = await CreateAsync(count, 0, paths[0]);
            for (int key = 1; key < paths.Length; key++)
            {
                using var fixture = await CreateAsync(count, key, paths[key]);
            }

            foreach (int consumers in new[] { 1, 4, 16 })
            {
                for (int run = 0; run <= runs; run++)
                {
                    await MeasureAsync(count, consumers, 1, run, paths, retained);
                    await MeasureAsync(count, consumers, 1, run, paths, null);
                    if (consumers > 1)
                    {
                        await MeasureAsync(count, consumers, consumers, run, paths, null);
                    }
                }
            }
        }
        finally
        {
            foreach (string path in paths)
                File.Delete(path);
            folder.Delete();
        }
    }

    private static async Task<PreparedReport> CreateAsync(int count, int key, string path)
    {
        var input = new ReuseWorkload("simple", count, key);
        var document = await new ReportPaginator().PrepareAsync(input.Request, ReuseMeasurement.Storage);
        try
        {
            RenderedReportFile.SavePackage(document, path, ReuseMeasurement.Limits);
            PageAudit.Check(document.GetPage(document.PageCount - 1), input.Prefix + count);
            if (input.Source.Reads != 1 || input.Source.Rows != count)
            {
                throw new InvalidDataException("Unexpected fixture size.");
            }
            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    private static async Task MeasureAsync(int count, int consumers, int keys, int run, string[] paths,
        PreparedReport? retained)
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        long start = 0;
        async Task<double> ReadAsync(int index)
        {
            int key = index % keys;
            await ready.Task;
            using var package = retained is null ? RenderedReportFile.OpenPackage(paths[key], ReuseMeasurement.Limits) : null;
            var page = retained is null ? package!.GetPage(0) : retained.GetPage(0);
            PageAudit.Check(page, $"K{key}-1");
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        var readers = Enumerable.Range(0, consumers).Select(ReadAsync).ToArray();
        long allocated = GC.GetTotalAllocatedBytes(true);
        start = Stopwatch.GetTimestamp();
        ready.SetResult();
        double[] latencyMs = await Task.WhenAll(readers);
        double elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (run == 0) return;
        using var process = Process.GetCurrentProcess();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            scenario = "readers",
            mode = retained is null ? "reopened" : "retained",
            count,
            run,
            consumers,
            keys,
            elapsedMs,
            latencyMs,
            allocatedBytes = GC.GetTotalAllocatedBytes(true) - allocated,
            peakBytes = process.PeakWorkingSet64
        }));
    }
}
