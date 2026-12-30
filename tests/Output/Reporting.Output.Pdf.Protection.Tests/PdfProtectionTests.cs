using System.Text;
using PdfSharp.Pdf.IO;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Protection.Tests;

public sealed class PdfProtectionTests
{
    [Fact]
    public async Task ExportAsync_ThreeAuthoringPaths_EncryptsMetadataAndPreservesPages()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var provider = new PdfProtectionProvider();
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file);
        using var prepared = new MemoryStream();
        using var direct = new MemoryStream();
        using var rendered = new MemoryStream();
        static void Configure(PdfOperationBuilder pdf) => pdf.Title("PrivateInvoice")
            .Protection(p => p.Printing(PdfPrintingPermission.LowResolution).AllowCopy(false));
        await exporter.ExportAsync(report, rendered, Configure);
        await exporter.ExportAsync(package, prepared, Configure, selection: PageRange.Parse("1"));
        await exporter.DrawAsync(report.Name, direct, canvas => RenderedReportPlayer.PlayPage(report.Pages[0], canvas), Configure);
        foreach (var (name, stream) in new[] { ("report", rendered), ("prepared", prepared), ("canvas", direct) })
        {
            var data = stream.ToArray();
            var text = Encoding.ASCII.GetString(data);
            Assert.StartsWith("%PDF-2.0", text);
            Assert.DoesNotContain("PrivateInvoice", text);
            Assert.DoesNotContain(TestProtectionPolicy.Owner, text);
            Assert.Contains("/AESV3", text);
            using var document = PdfReader.Open(stream, TestProtectionPolicy.Owner, PdfDocumentOpenMode.Import);
            Assert.Equal("PrivateInvoice", document.Info.Title);
            Assert.Equal(name == "report" ? report.PageCount : 1, document.PageCount);
            if (Environment.GetEnvironmentVariable("OMNI_PROTECTION_CORPUS") is { } folder)
                await File.WriteAllBytesAsync(Path.Combine(Directory.CreateDirectory(folder).FullName, name + ".pdf"), data);
        }

        if (Environment.GetEnvironmentVariable("OMNI_PROTECTION_CORPUS") is { } path)
            await File.WriteAllBytesAsync(Path.Combine(path, "original.pdf"), new SkiaPdfExporter().ExportToBytes(report));
    }
}
