using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed class SignedDownloadTests
{
    [Fact]
    public async Task ExportPagesAsync_RepdocRange_PreservesOriginalScopeAndRequiresGrant()
    {
        using var identity = new TestIdentity();
        var downloads = new SignedPdfDownloads(new PdfOptionsBuilder().WithDigitalSignature(identity));
        var report = await new Sample40_Shipping().Build().PaginateAsync();
        using var data = new MemoryStream();
        RenderedReportFile.Save(report, data);
        data.Position = 0;
        using var package = RenderedReportFile.OpenPackage(data);
        using var output = new MemoryStream();
        var range = new PageRange(2, 3);
        var operation = downloads.Create(PdfProfile.Standard, package.PageCount, range);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => operation.ExportAsync(package, output, range));
        Assert.Equal(3, identity.LastRequest!.PageCount);
        Assert.Equal(range, identity.LastRequest.Selection);
        Assert.Equal(0, output.Length);
        identity.Grant = identity.Grant! with { AllowPartialDocument = true };
        await operation.ExportAsync(package, output, range);
        Assert.True(output.Length > 0);
    }

    [Fact]
    public async Task Create_InvalidSelectionOrUnavailableProfile_RejectsBeforeAuthorization()
    {
        using var identity = new TestIdentity();
        var downloads = new SignedPdfDownloads(new PdfOptionsBuilder()
            .Profile(PdfProfile.Standard, allowSelection: true).WithDigitalSignature(identity));
        Assert.True(downloads.Supports(PdfProfile.Standard));
        Assert.False(downloads.Supports(PdfProfile.PdfA2b));
        Assert.Throws<ArgumentOutOfRangeException>(() => downloads.Create(PdfProfile.Standard, 1, PageRange.Single(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => downloads.Create(PdfProfile.Standard, 1, default(PageRange)));
        var operation = downloads.Create(PdfProfile.Standard, 3);
        Assert.Throws<InvalidOperationException>(() => operation.WithProfile(PdfProfile.PdfA2b));
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidOperationException>(() => operation.ExportPagesAsync("Partial", [], output));
        Assert.Null(identity.LastRequest);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_CancelledOrSynchronous_DoesNotStartSigning()
    {
        using var identity = new TestIdentity();
        var report = await new Sample40_Shipping().Build().PaginateAsync();
        var operation = new SignedPdfDownloads(new PdfOptionsBuilder().WithDigitalSignature(identity))
            .Create(PdfProfile.Standard, report.PageCount);
        using var output = new MemoryStream();
        Assert.Throws<NotSupportedException>(() => operation.Export(report, output));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            operation.ExportAsync(report, output, new CancellationToken(true)));
        Assert.Null(identity.LastRequest);
        Assert.Equal(0, output.Length);
        Assert.DoesNotContain("secret", operation.FailureMessage(new Exception("secret")));
        Assert.Contains("unknown", operation.FailureMessage(new PdfSigningOutcomeUnknownException(Guid.NewGuid())));
    }
}
