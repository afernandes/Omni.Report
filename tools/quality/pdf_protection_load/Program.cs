using System.Diagnostics;
using System.Text.Json;
using Reporting.Layout;
using Reporting.Output.Pdf;
using Reporting.Output.Pdf.Protection;
using Reporting.Output.Pdf.Protection.Tests;

using var provider = new PdfProtectionProvider(new PdfProtectionOptions { MaxConcurrentJobs = 2 });
var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
using var ready = new CountdownEvent(2);
using var release = new ManualResetEventSlim();
using var process = Process.GetCurrentProcess();
long managed = 0, privateBytes = 0;
var clock = Stopwatch.StartNew();
using var timer = new Timer(_ =>
{
    lock (process)
    {
        process.Refresh();
        managed = Math.Max(managed, GC.GetTotalMemory(false));
        privateBytes = Math.Max(privateBytes, process.PrivateMemorySize64);
    }
}, null, 0, 25);

async Task<long> RunAsync(string name, Action<PdfProtectionStage> observe, CancellationToken token = default)
{
    using var package = RenderedReportFile.OpenPackage(args[0], new RepDocLimits { MaxMaterializedBytes = 1 });
    if (package.PageCount != 2273) throw new InvalidDataException("Expected 2,273 pages.");
    using var output = new FileStream(Path.Combine(args[1], name + ".pdf"), FileMode.CreateNew, FileAccess.Write);
    var recorder = new StageRecorder(observe);
    try
    {
        await exporter.ExportAsync(package, output, pdf => pdf.ProtectionProgress(recorder), token);
        if (output.Length == 0 || token.IsCancellationRequested) throw new InvalidOperationException(name);
        return output.Length;
    }
    catch (OperationCanceledException) when (token.IsCancellationRequested && output.Length == 0)
    {
        return 0;
    }
}

void HoldSlot(PdfProtectionStage stage)
{
    if (stage != PdfProtectionStage.Rendering) return;
    ready.Signal();
    if (!release.Wait(TimeSpan.FromMinutes(1))) throw new TimeoutException();
}

var first = Task.Run(() => RunAsync("first", HoldSlot));
var second = Task.Run(() => RunAsync("second", HoldSlot));
using var queued = new CancellationTokenSource();
try
{
    if (!ready.Wait(TimeSpan.FromMinutes(1))) throw new TimeoutException();
    var waiting = false;
    var third = RunAsync("queued", stage =>
    {
        if (stage == PdfProtectionStage.Waiting) waiting = true;
        if (stage == PdfProtectionStage.Rendering) throw new InvalidOperationException("Exceeded job limit.");
    }, queued.Token);
    if (!waiting || third.IsCompleted) throw new InvalidOperationException("Expected a queued job.");
    queued.Cancel();
    if (await third != 0) throw new InvalidOperationException("Unexpected queued output.");
}
finally
{
    release.Set();
}

var sizes = await Task.WhenAll(first, second);
var concurrentMs = clock.Elapsed.TotalMilliseconds;
await timer.DisposeAsync();
using var active = new CancellationTokenSource();
var cancelled = await RunAsync("active", stage =>
{
    if (stage == PdfProtectionStage.Verifying) active.Cancel();
}, active.Token);
var remaining = Directory.GetFiles(Path.GetTempPath(), "omni-archive-*.tmp").Length;
if (cancelled != 0 || remaining != 0) throw new InvalidOperationException("Cancellation leaked output.");
Console.WriteLine(JsonSerializer.Serialize(new
{
    concurrentMs,
    managed,
    privateBytes,
    sizes,
    queuedBytes = new FileInfo(Path.Combine(args[1], "queued.pdf")).Length,
    cancelledBytes = cancelled,
    remaining
}));
