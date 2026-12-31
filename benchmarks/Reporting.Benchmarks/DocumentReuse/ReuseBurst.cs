using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Reporting.Layout;

namespace Reporting.Benchmarks.DocumentReuse;

/// <summary>Measures a single wave of requests. All state is local to the wave and discarded afterwards.</summary>
internal static class ReuseBurst
{
    internal static async Task RunAsync(string[] args)
    {
        if (args is not [var size, var repeat] || !int.TryParse(size, out int count) || count is < 1 or > 10000 ||
            !int.TryParse(repeat, out int runs) || runs is < 1 or > 100)
        {
            throw new ArgumentException("Expected --reuse-burst <rows per key: 1..10000> <runs: 1..100>.");
        }

        foreach (int consumers in new[] { 1, 4, 16 })
        {
            for (int run = 0; run <= runs; run++)
            {
                foreach (bool shared in new[] { true, false })
                {
                    if (consumers == 1 && !shared)
                    {
                        continue;
                    }
                    await MeasureAsync(count, consumers, shared, run);
                }
            }
        }
    }

    private static async Task MeasureAsync(int count, int consumers, bool shared, int run)
    {
        var folder = Directory.CreateTempSubdirectory("burst-");
        int keys = shared ? 1 : consumers;
        var sources = Enumerable.Range(0, keys).Select(key => new ReuseWorkload("slow", count, key)).ToArray();
        var independent = Enumerable.Range(0, consumers)
            .Select(index => new ReuseWorkload("slow", count, index % keys)).ToArray();
        var pending = new ConcurrentDictionary<int, Lazy<Task<PreparedReport>>>();
        string PathFor(int key) => Path.Combine(folder.FullName, $"{key}.repdoc");

        async Task Independent(int index)
        {
            var input = independent[index];
            using var copy = await new ReportPaginator().PrepareAsync(input.Request);
            PageAudit.Check(copy.GetPage(0), input.Prefix + "1");
            if (input.Source.Reads != 1 || input.Source.Rows != count)
            {
                throw new InvalidDataException("Unexpected independent source reads.");
            }
        }

        async Task Retain(int key)
        {
            var input = sources[key];
            var lazy = pending.GetOrAdd(key, _ => new Lazy<Task<PreparedReport>>(
                () => new ReportPaginator().PrepareAsync(input.Request)));
            var document = await lazy.Value;
            PageAudit.Check(document.GetPage(0), input.Prefix + "1");
        }

        Task Open(int key)
        {
            using var document = RenderedReportFile.OpenPackage(PathFor(key));
            PageAudit.Check(document.GetPage(0), sources[key].Prefix + "1");
            return Task.CompletedTask;
        }

        async Task Wave(string mode, Func<int, Task> visit)
        {
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            long start = 0;
            async Task<double> ReadAsync(int index)
            {
                await ready.Task;
                await visit(mode == "independent" ? index : index % keys);
                return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }

            var readers = Enumerable.Range(0, consumers).Select(ReadAsync).ToArray();
            int before = sources.Sum(input => input.Source.Reads);
            long allocated = GC.GetTotalAllocatedBytes(true);
            start = Stopwatch.GetTimestamp();
            ready.SetResult();
            double[] latencyMs = await Task.WhenAll(readers);
            double elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            int reads = mode == "independent"
                ? independent.Sum(input => input.Source.Reads)
                : sources.Sum(input => input.Source.Reads) - before;
            if (reads != (mode == "independent" ? consumers : mode == "miss" ? keys : 0))
            {
                throw new InvalidDataException("Unexpected number of producers.");
            }
            if (run > 0)
            {
                using var process = Process.GetCurrentProcess();
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    scenario = "burst",
                    mode,
                    count,
                    run,
                    consumers,
                    keys,
                    elapsedMs,
                    latencyMs,
                    reads,
                    allocatedBytes = GC.GetTotalAllocatedBytes(true) - allocated,
                    peakBytes = process.PeakWorkingSet64
                }));
            }
        }

        try
        {
            // Alternate the baseline to reduce the impact of warm-up and scheduling order.
            if (run % 2 == 0) await Wave("independent", Independent);
            await Wave("miss", Retain);
            if (run % 2 != 0) await Wave("independent", Independent);
            await Wave("retained", Retain);
            for (int key = 0; key < keys; key++)
            {
                if (sources[key].Source.Rows != count)
                {
                    throw new InvalidDataException("Incomplete source read.");
                }
                RenderedReportFile.SavePackage(await pending[key].Value, PathFor(key));
            }
            await Wave("reopened", Open);
        }
        finally
        {
            foreach (var entry in pending.Values)
            {
                if (entry.IsValueCreated && entry.Value.IsCompletedSuccessfully)
                {
                    (await entry.Value).Dispose();
                }
            }
            for (int key = 0; key < keys; key++)
            {
                File.Delete(PathFor(key));
            }
            folder.Delete();
        }
    }
}
