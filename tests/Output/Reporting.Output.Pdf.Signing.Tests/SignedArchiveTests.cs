using Reporting.Layout;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed partial class SignedArchiveTests
{
    [Fact]
    public async Task ExportAsync_PreparedDesignerAndConfiguredCorpus_ValidatesBeforeDelivery()
    {
        var shipping = new Sample40_Shipping();
        var model = shipping.Build();
        var serializer = new OmniPackageSerializer();
        var restored = serializer.LoadFromBytes(serializer.SaveToBytes(model.Definition));
        using var designer = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = restored,
            DataSources = model.DataSources
        });
        using var identity = new TestIdentity();
        using var preview = new MemoryStream();
        await new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(designer, preview);
        Assert.Equal(3, designer.PageCount);
        Assert.True(preview.Length > 0);
        if (Environment.GetEnvironmentVariable("OMNI_SIGNED_CORPUS") is not { } directory) return;
        using var authority = new TestTimestampAuthority();
        var service = new SimulatedCmsService(identity.Grant!.Signer) { LoseResponse = true };
        identity.Grant = identity.Grant with
        {
            Timestamp = authority.Policy,
            Signer = new RemotePdfCmsSigner(service, TimeSpan.FromSeconds(30))
        };
        var jar = Environment.GetEnvironmentVariable("OMNI_SIGNING_JAR") ?? throw new InvalidOperationException("Missing veraPDF CLI.");
        Directory.CreateDirectory(directory);
        var options = new PdfSigningOptions
        {
            Pdf = new PdfOptionsBuilder().Profile(PdfProfile.PdfA2b)
                .VerifyArchives(new VeraPdfValidator(jar, directory)).Build()
        };
        var exporter = options.WithDigitalSignature(identity);
        using var metrics = new SkiaRenderingContext();
        using (var output = File.Create(Path.Combine(directory, "designer.pdf")))
        {
            await exporter.ExportAsync(designer, output);
        }
        var canvas = shipping.Record(metrics);
        var shipment = await model.PaginateAsync();
        await Save("sales", await Sample01_VendasPorCliente.Build().PaginateAsync());
        await Save("watermark", await Sample26_WatermarkedInvoice.BuildCopies().PaginateAsync());
        await Save("receipt", await Sample32_RichReceipt.Build().PaginateAsync());
        await Save("links", await Sample33_RichContract.Build().PaginateAsync());
        await Save("matrix", await Sample34_RichTablix.Build().PaginateAsync());
        await Save("shipping", shipment);
        await Save("canvas", canvas);
        using (var output = File.Create(Path.Combine(directory, "direct.pdf")))
        {
            await exporter.DrawAsync("Shipping", output, context =>
            {
                foreach (var page in canvas.Pages) RenderedReportPlayer.PlayPage(page, context);
            });
        }
        var path = Path.Combine(directory, "shipping.repdoc");
        RenderedReportFile.Save(shipment, path);
        using var package = RenderedReportFile.OpenPackage(path, new RepDocLimits { MaxMaterializedBytes = 1 });
        identity.Grant = identity.Grant! with { AllowPartialDocument = true };
        using (var output = File.Create(Path.Combine(directory, "selected.pdf")))
        {
            await exporter.ExportAsync(package, output, new PageRange(2, 3));
        }
        if (Environment.GetEnvironmentVariable("OMNI_LARGE_DOCUMENT") is { } input)
        {
            using var large = RenderedReportFile.OpenPackage(input, new RepDocLimits { MaxMaterializedBytes = 1 });
            using var output = File.Create(Path.Combine(directory, "large.pdf"));
            await exporter.ExportAsync(large, output);
        }

        string[] documents = ["designer", "sales", "watermark", "receipt", "links", "matrix", "shipping", "canvas", "direct", "selected"];
        foreach (var name in documents)
        {
            var bytes = await File.ReadAllBytesAsync(Path.Combine(directory, name + ".pdf"));
            SignedOutputCheck.Verify(bytes, identity.Certificate);
        }
        if (Environment.GetEnvironmentVariable("OMNI_LARGE_DOCUMENT") is not null)
        {
            var bytes = await File.ReadAllBytesAsync(Path.Combine(directory, "large.pdf"));
            SignedOutputCheck.Verify(bytes, identity.Certificate);
        }

        Assert.Equal(service.Submissions, service.Signatures);
        Assert.Equal(service.Signatures, service.Queries);

        async Task Save(string name, RenderedReport report)
        {
            using var output = File.Create(Path.Combine(directory, name + ".pdf"));
            await exporter.ExportAsync(report, output);
        }
    }
}
