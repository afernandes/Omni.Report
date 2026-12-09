using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Omni.Localization;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public sealed class ViewerLocalizationTests : BunitContext
{
    [Theory]
    [InlineData("en-US", "No report loaded.")]
    [InlineData("pt-BR", "Nenhum relatório carregado.")]
    [InlineData("ja-JP", "No report loaded.")]
    public void Render_EmptyReport_UsesAmbientLanguageOrEnglishFallback(string cultureName, string expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            Services.AddOmniReportViewer();
            JSInterop.Mode = JSRuntimeMode.Loose;
            var viewer = Render<ReportViewer>();
            Assert.Contains(expected, viewer.Find(".omni-viewer").TextContent);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void Render_StandaloneViewerWithOmniLocalization_UsesEnglishWithoutReportResource()
    {
        Services.AddSingleton(new ReportViewerOptions());
        Services.AddOmniLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var viewer = Render<ReportViewer>();

        Assert.Contains("No report loaded.", viewer.Find(".omni-viewer").TextContent);
    }

    [Fact]
    public void Render_ExistingViewerLocalizer_PreservesHostTranslation()
    {
        Services.AddOmniReportViewer();
        Services.AddSingleton<IStringLocalizer<ReportViewer>, CustomViewerLocalizer>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        var viewer = Render<ReportViewer>();
        Assert.Contains("Choose a delivery to preview.", viewer.Find(".omni-viewer").TextContent);
    }
}
