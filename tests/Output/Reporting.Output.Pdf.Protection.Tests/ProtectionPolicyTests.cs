using System.Text.Json;
using PdfSharp.Pdf.IO;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Protection.Tests;

public sealed class ProtectionPolicyTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad\nvalue")]
    [InlineData("missing\u200djoiner")]
    [InlineData("a\u0301")]
    [InlineData(TestProtectionPolicy.Owner)]
    public void Protect_InvalidOrRepeatedPassword_RefusesCredentials(string user)
    {
        Assert.Throws<ArgumentException>(() => PdfProtectionDecision.Protect(user, TestProtectionPolicy.Owner));
    }

    [Fact]
    public void Protect_InternationalPassword_EnforcesUtf8BoundaryWithoutExposingSecrets()
    {
        var user = new string('é', 63) + "1";
        var grant = PdfProtectionDecision.Protect(user, TestProtectionPolicy.Owner);
        Assert.DoesNotContain(user, grant.ToString());
        Assert.DoesNotContain(TestProtectionPolicy.Owner, JsonSerializer.Serialize(grant));
        Assert.Throws<ArgumentException>(() => PdfProtectionDecision.Protect(user + "2", TestProtectionPolicy.Owner));
    }

    [Fact]
    public async Task PrepareAsync_RequiredProtection_BlocksPrintAndArchiveBeforeGeneration()
    {
        using var provider = new PdfProtectionProvider();
        var policy = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        var operation = new PdfOperationBuilder();
        var renderer = new SkiaPdfExporter();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await policy.PrepareAsync(renderer, "Invoice", 1, null, null, default, PdfPurpose.Print));
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await policy.PrepareAsync(new SkiaPdfExporter(new() { Profile = PdfProfile.PdfA2b }),
                "Invoice", 1, null, null, default));
        var selected = await operation.PrepareDownloadAsync(renderer, "Invoice", 1, null, policy, default);
        Assert.IsType<ProtectedPdfOperation>(selected);
        Assert.Same(renderer, await new ProtectedPdfExporter(provider,
            new TestProtectionPolicy(_ => PdfProtectionDecision.Optional()))
            .PrepareAsync(renderer, "Invoice", 1, null, null, default));
    }

    [Fact]
    public async Task PrepareDownloadAsync_DisabledOrMissingPolicy_NeverFallsBackToPlainPdf()
    {
        using var provider = new PdfProtectionProvider();
        var policy = new ProtectedPdfExporter(provider, new TestProtectionPolicy(_ => PdfProtectionDecision.Disabled()));
        var operation = new PdfOperationBuilder().Protection(p => p.AllowModify(true));
        var renderer = new SkiaPdfExporter();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await operation.PrepareDownloadAsync(renderer, "Invoice", 1, null, null, default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            await operation.PrepareDownloadAsync(renderer, "Invoice", 1, null, policy, default));
        Assert.Throws<InvalidOperationException>(() => renderer.WithOptions(operation));
    }

    [Fact]
    public async Task DrawAsync_ForbiddenException_StopsBeforeDrawing()
    {
        using var provider = new PdfProtectionProvider();
        using var output = new MemoryStream();
        var drawn = false;
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy(request =>
            request.Permissions.AllowModify ? null : PdfProtectionDecision.Optional()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => exporter.DrawAsync("Invoice", output,
            _ => drawn = true, pdf => pdf.Protection(p => p.AllowModify(true))));
        Assert.False(drawn);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_PolicyFailure_RedactsExceptionAndSuppressesOutput()
    {
        using var provider = new PdfProtectionProvider();
        var policy = new TestProtectionPolicy(_ => throw new InvalidOperationException(TestProtectionPolicy.Owner));
        var exporter = new ProtectedPdfExporter(provider, policy);
        using var output = new MemoryStream();
        var error = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            exporter.DrawAsync("Invoice", output, _ => throw new InvalidOperationException()));
        Assert.DoesNotContain(TestProtectionPolicy.Owner, error.ToString());
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_ConcurrentPermissionsAndTitles_IsolatesOverridesAndDefaults()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var provider = new PdfProtectionProvider(new()
        {
            Defaults = new PdfPermissions { AllowCopy = true, Printing = PdfPrintingPermission.HighQuality }
        });
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        async Task VerifyAsync(string name, bool? modify)
        {
            using var output = new MemoryStream();
            await exporter.ExportAsync(report, output, pdf =>
            {
                pdf.Title(name);
                if (modify.HasValue)
                {
                    pdf.Protection(p => p.AllowModify(modify.Value).AllowCopy(!modify.Value)
                        .AllowAssembly(modify.Value).AllowAnnotations(modify.Value)
                        .AllowFormFilling(modify.Value).Printing(PdfPrintingPermission.None));
                }
            });
            output.Position = 0;
            using var doc = PdfReader.Open(output, TestProtectionPolicy.Reader, PdfDocumentOpenMode.Import);
            Assert.Equal(name, doc.Info.Title);
            var settings = doc.SecuritySettings;
            Assert.Equal(modify == true, settings.PermitModifyDocument);
            Assert.Equal(modify != true, settings.PermitExtractContent);
            Assert.Equal(modify == true, settings.PermitAssembleDocument);
            Assert.Equal(modify == true, settings.PermitAnnotations);
            Assert.Equal(modify == true, settings.PermitFormsFill);
            Assert.Equal(modify is null, settings.PermitPrint);
            Assert.Equal(modify is null, settings.PermitFullQualityPrint);
            if (Environment.GetEnvironmentVariable("OMNI_PROTECTION_CORPUS") is { } folder)
                await File.WriteAllBytesAsync(Path.Combine(Directory.CreateDirectory(folder).FullName, name + ".pdf"), output.ToArray());
        }

        await Task.WhenAll(Task.Run(() => VerifyAsync("editable", true)), Task.Run(() => VerifyAsync("locked", false)));
        await VerifyAsync("defaults", null);
    }

    [Fact]
    public async Task ExportAsync_ArchiveOrCancelledPolicy_NeverDraws()
    {
        using var provider = new PdfProtectionProvider();
        using var output = new MemoryStream();
        using var source = new CancellationTokenSource();
        var authorized = 0;
        var policy = new TestProtectionPolicy(request =>
        {
            Assert.Null(request.PageCount);
            Assert.Equal(PdfPurpose.Download, request.Purpose);
            authorized++;
            source.Cancel();
            return PdfProtectionDecision.Protect(TestProtectionPolicy.Reader, TestProtectionPolicy.Owner);
        });
        var exporter = new ProtectedPdfExporter(provider, policy, new PdfExportOptions { AllowProfileSelection = true });
        var drawn = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() => exporter.DrawAsync("Invoice", output,
            _ => drawn = true, pdf => pdf.Profile(PdfProfile.PdfA2b)));
        Assert.Equal(0, authorized);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => exporter.DrawAsync("Invoice", output,
            _ => drawn = true, cancellationToken: source.Token));
        Assert.Equal(1, authorized);
        Assert.False(drawn);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_SelectedPackage_AuthorizesOriginalRangeAndTotal()
    {
        var report = await Sample26_WatermarkedInvoice.BuildCopies().PaginateAsync();
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file);
        using var provider = new PdfProtectionProvider();
        using var output = new MemoryStream();
        PdfProtectionRequest? received = null;
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy(request =>
        {
            received = request;
            return PdfProtectionDecision.Protect(TestProtectionPolicy.Reader, TestProtectionPolicy.Owner);
        }));
        await exporter.ExportAsync(package, output, pdf => pdf.Title("Display only"), selection: new PageRange(2, 3));
        Assert.NotNull(received);
        Assert.Equal(report.Name, received.DocumentName);
        Assert.Equal(report.PageCount, received.PageCount);
        Assert.Equal(new PageRange(2, 3), received.Selection);
        output.Position = 0;
        using var document = PdfReader.Open(output, TestProtectionPolicy.Reader, PdfDocumentOpenMode.Import);
        Assert.Equal(2, document.PageCount);
    }

    [Fact]
    public async Task ExportAsync_StorageLimitOrCancellation_ReleasesSlotAndDeliversNothing()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var provider = new PdfProtectionProvider(new() { MaxConcurrentJobs = 1, MaxDocumentBytes = 64 });
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        using var output = new MemoryStream();
        using var cancellation = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => exporter.DrawAsync("Invoice", output, canvas =>
        {
            RenderedReportPlayer.PlayPage(report.Pages[0], canvas);
            cancellation.Cancel();
        }, cancellationToken: cancellation.Token));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            exporter.ExportAsync(report, output).WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(0, output.Length);
    }
}
