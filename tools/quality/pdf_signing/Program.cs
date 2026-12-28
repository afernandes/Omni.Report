using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using Reporting.Benchmarks;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
#if SIGNING
using Reporting.Output.Pdf.Signing;
using Reporting.Output.Pdf.Signing.Tests;
#endif

var mode = args[0];
var options = new PdfExportOptions { CreationDate = DateTime.UnixEpoch };
using var process = Process.GetCurrentProcess();
long managed = 0;
long privateBytes = 0;
long staged = 0;
int stages = 0;

void Sample()
{
    lock (process)
    {
        process.Refresh();
        managed = Math.Max(managed, GC.GetTotalMemory(false));
        privateBytes = Math.Max(privateBytes, process.PrivateMemorySize64);
    }
}

using var listener = new MeterListener
{
    InstrumentPublished = (instrument, subscriber) =>
    {
        if (instrument.Meter.Name == "OmniReport" && instrument.Name == "omnireport.pdf.staged.bytes")
            subscriber.EnableMeasurementEvents(instrument);
    }
};
listener.SetMeasurementEventCallback<long>((_, bytes, _, _) =>
{
    staged += bytes;
    stages++;
});
listener.Start();
#if SIGNING
using var identity = mode == "signed" ? new TestIdentity() : null;
#endif
var start = GC.GetTotalAllocatedBytes(true);
using var timer = new Timer(_ => Sample(), null, 0, 25);
var clock = Stopwatch.StartNew();
using var package = RenderedReportFile.OpenPackage(args[1], new RepDocLimits { MaxMaterializedBytes = 1 });
double first;
await using (var output = new PdfMeasurementStream(args[2], clock))
{
#if SIGNING
    if (identity is not null)
    {
        var exporter = new PdfSigningOptions { Pdf = options }.WithDigitalSignature(identity);
        await exporter.ExportAsync(package, output);
    }
    else
#endif
    {
        await new SkiaPdfExporter(options).ExportAsync(package, output);
    }
    first = output.FirstWriteMs;
}
clock.Stop();
await timer.DisposeAsync();
Sample();
var remaining = Directory.GetFiles(Path.GetTempPath(), "omni-archive-*.tmp").Length;
Console.WriteLine(JsonSerializer.Serialize(new
{
    mode,
    pages = package.PageCount,
    first,
    elapsed = clock.Elapsed.TotalMilliseconds,
    managed,
    privateBytes,
    resident = process.PeakWorkingSet64,
    allocated = GC.GetTotalAllocatedBytes(true) - start,
    stages,
    staged,
    remaining,
    bytes = new FileInfo(args[2]).Length
}));
if (first <= 0 || remaining != 0 || stages != (mode == "signed" ? 1 : 0))
    throw new InvalidOperationException("Unexpected output or staging behavior.");
