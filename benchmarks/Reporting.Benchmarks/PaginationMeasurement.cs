using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Reporting.Benchmarks;

/// <summary>Runs one delivery scenario per process so peak working sets remain comparable.</summary>
internal static class PaginationMeasurement
{
    public static async Task RunAsync(string mode, bool steady)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        var scenario = new TwoPassBenchmarks { Rows = 1_000 };
        scenario.Setup();
        Func<Task<int>> paginate = mode == "single" ? scenario.SinglePass : scenario.TwoPasses;
        const int batchSize = 10;
        // Longer warm-up helps separate tiered compilation from sustained throughput.
        int warmupBatches = steady ? 30 : 5;
        int samples = steady ? 25 : 15;
        var elapsed = new double[samples];
        var allocated = new long[samples];
        int pages = await paginate();
        for (int batch = -warmupBatches; batch < samples; batch++)
        {
            long startBytes = GC.GetTotalAllocatedBytes(precise: true);
            long start = Stopwatch.GetTimestamp();
            for (int iteration = 0; iteration < batchSize; iteration++)
            {
                if (await paginate() != pages) throw new InvalidOperationException("Page count changed between runs.");
            }
            var duration = Stopwatch.GetElapsedTime(start);
            long bytes = GC.GetTotalAllocatedBytes(precise: true) - startBytes;
            if (batch < 0) continue;
            elapsed[batch] = duration.TotalMilliseconds / batchSize;
            allocated[batch] = bytes / batchSize;
        }

        using var process = Process.GetCurrentProcess();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            mode,
            scenario.Rows,
            pages,
            batchSize,
            warmupBatches,
            samples,
            medianMilliseconds = elapsed.Order().ElementAt(samples / 2),
            medianAllocatedBytes = allocated.Order().ElementAt(samples / 2),
            peakWorkingSetBytes = process.PeakWorkingSet64
        }));
    }
}
