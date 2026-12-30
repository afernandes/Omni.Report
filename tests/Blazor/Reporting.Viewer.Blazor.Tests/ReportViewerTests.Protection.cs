using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Output.Pdf;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task Export_RequiredProtection_HidesAlternativesAndCancelsBeforeAuthorization()
    {
        var policy = new PromptDownloadPolicy(true);
        Services.AddSingleton<IPdfDownloadPolicy>(policy);
        Services.AddSingleton(new PdfExportOptions { AllowProfileSelection = true });
        Services.AddSingleton<ISignedPdfDownloads>(new TestSignedDownloads());
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, BuildSampleReport()));
        Assert.Empty(cut.FindAll(".pdf-profile"));
        var pending = cut.Find(".pdf-action button").ClickAsync(new());
        cut.WaitForElement(".pdf-dialog fieldset[disabled]");
        cut.Find(".pdf-dialog [data-dismiss]").Click();
        await pending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(policy.Requested);
        Assert.Empty(cut.FindAll(".pdf-dialog"));
    }

    [Fact]
    public async Task Export_OptionalProtection_RejectsOrdinaryOutputAfterConfirmation()
    {
        var policy = new PromptDownloadPolicy(false);
        Services.AddSingleton<IPdfDownloadPolicy>(policy);
        var delivered = false;
        var cut = Render<ReportViewer>(p => p.Add(v => v.Report, BuildSampleReport())
            .Add(v => v.OnExported, _ => { delivered = true; }));
        cut.Find(".pdf-profile select").Change("Protected");
        var pending = cut.Find(".pdf-action button").ClickAsync(new());
        cut.WaitForElement(".pdf-dialog input").Change(true);
        cut.Find(".pdf-dialog .confirm").Click();
        await pending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(policy.Requested?.AllowCopy);
        Assert.False(delivered);
    }
}
