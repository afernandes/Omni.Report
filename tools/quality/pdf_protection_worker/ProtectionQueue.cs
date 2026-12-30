using System.Threading.Channels;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Pdf.Protection;
using Reporting.Output.Pdf.Protection.Tests;

internal static class ProtectionQueue
{
    public static async Task RunAsync(string folder, CancellationToken token)
    {
        var queue = Channel.CreateBounded<string>(3);
        foreach (var name in new[] { "shipping", "contract", "matrix" })
            await queue.Writer.WriteAsync(name, token);
        queue.Writer.Complete();

        using var provider = new PdfProtectionProvider(new() { MaxConcurrentJobs = 2 });
        await Parallel.ForEachAsync(queue.Reader.ReadAllAsync(token),
            new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = token },
            async (name, cancellation) =>
            {
                var exporter = new SkiaPdfExporter().WithProtection(provider, new TestProtectionPolicy());
                await using var input = File.OpenRead(Path.Combine(folder, name + ".repdoc"));
                using var document = RenderedReportFile.OpenPackage(input, new() { MaxMaterializedBytes = 1 });
                var selection = new PageRange(Math.Max(1, document.PageCount - 1), document.PageCount);
                var destination = Path.Combine(folder, name + ".worker.pdf");
                var temporary = Path.Combine(folder, Path.GetRandomFileName());
                await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    try
                    {
                        await exporter.ExportAsync(document, stream, pdf => pdf.Protection(p => p.AllowCopy(false)),
                            cancellation, selection);
                        await stream.FlushAsync(cancellation);
                    }
                    catch
                    {
                        await stream.DisposeAsync();
                        File.Delete(temporary);
                        throw;
                    }
                }
                try
                {
                    cancellation.ThrowIfCancellationRequested();
                    File.Move(temporary, destination);
                }
                finally
                {
                    File.Delete(temporary);
                }
            });
    }
}
