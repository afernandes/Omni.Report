using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Reporting.Layout;

namespace Reporting.Benchmarks.DocumentReuse;

/// <summary>Creates a fresh copy without populating the Windows file cache, then opens it twice.</summary>
internal static class ReuseDisk
{
    internal static async Task RunAsync(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The unbuffered fixture writer requires Windows.");
        }
        if (args is not [var size, var repeat] || !int.TryParse(size, out int count) || count is < 1 or > 1000000 ||
            !int.TryParse(repeat, out int runs) || runs is < 1 or > 100)
        {
            throw new ArgumentException("Expected --reuse-io <rows> <runs>.");
        }

        var workload = new ReuseWorkload("simple", count, 0);
        using var bytes = new MemoryStream();
        using (var prepared = await new ReportPaginator().PrepareAsync(workload.Request, ReuseMeasurement.Storage))
        {
            RenderedReportFile.SavePackage(prepared, bytes, ReuseMeasurement.Limits);
        }
        var folder = Directory.CreateTempSubdirectory("reuse-io-");
        string path = Path.Combine(folder.FullName, "copy.repdoc");
        try
        {
            for (int run = 0; run <= runs; run++)
            {
                WriteUnbuffered(path, bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length)));
                double coldMs = OpenFirst(path);
                double warmMs = OpenFirst(path);
                File.Delete(path);
                if (run > 0)
                {
                    Console.WriteLine(JsonSerializer.Serialize(new
                    {
                        scenario = "disk",
                        count,
                        run,
                        coldMs,
                        warmMs,
                        packageBytes = bytes.Length
                    }));
                }
            }
        }
        finally
        {
            File.Delete(path);
            folder.Delete();
        }
    }

    private static double OpenFirst(string path)
    {
        var timer = Stopwatch.StartNew();
        using var package = RenderedReportFile.OpenPackage(path, ReuseMeasurement.Limits);
        var page = package.GetPage(0);
        double ms = timer.Elapsed.TotalMilliseconds;
        PageAudit.Check(page, "K0-1");
        return ms;
    }

    private static void WriteUnbuffered(string path, ReadOnlySpan<byte> source)
    {
        // FILE_FLAG_NO_BUFFERING requires sector-aligned addresses, lengths and offsets.
        const FileOptions noBuffering = (FileOptions)0x20000000;
        const int alignment = 4096;
        const int chunk = 128 * 1024;
        using var file = File.OpenHandle(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            noBuffering | FileOptions.WriteThrough);
        byte[] pinned = GC.AllocateUninitializedArray<byte>(chunk + alignment, pinned: true);
        nint address = Marshal.UnsafeAddrOfPinnedArrayElement(pinned, 0);
        var buffer = pinned.AsSpan((int)(-address & (alignment - 1)), chunk);
        for (int offset = 0; offset < source.Length; offset += chunk)
        {
            int length = Math.Min(chunk, source.Length - offset);
            source.Slice(offset, length).CopyTo(buffer);
            int padded = (length + alignment - 1) & -alignment;
            buffer[length..padded].Clear();
            RandomAccess.Write(file, buffer[..padded], offset);
        }
        RandomAccess.SetLength(file, source.Length);
        RandomAccess.FlushToDisk(file);
    }
}
