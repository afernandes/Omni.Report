using System.Globalization;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class RdlGlobalizationTests
{
    [Fact]
    public async Task SaveRdl_LocalizedTemplate_ReopensWithStableKeysAndPrintReadyContent()
    {
        var source = ReportBuilder.Create("Billing").Language("en-US")
            .Message("billing.Total", "Total {0}")
            .Translate("pt", "billing.Total", "Total {0}", "Valor {0}")
            .Translate("pt", "heading.Text", "Invoice", "Fatura")
            .Detail(band => band.Height(10).Label("Invoice").Id("heading").At(0, 0).Size(90, 6))
            .Build();
        var state = new DesignerState { RdlAdapter = new RdlAdapter() };
        state.LoadDefinition(source.TemplateDefinition);
        var bytes = state.SaveRdl(false, out var warnings);
        Assert.Contains(warnings, message => message.StartsWith("RDL_GLOBALIZATION:", StringComparison.Ordinal));
        Assert.Throws<RdlMigrationException>(() => state.SaveRdl(true, out _));
        var restored = new DesignerState { RdlAdapter = new RdlAdapter() };
        restored.LoadRdl(bytes);
        var model = restored.BuildDefinition();
        Assert.Equal("en-US", model.Metadata["Language"]);
        Assert.Equal("Total {0}", model.Messages["billing.Total"]);
        var language = new ReportLanguage("pt-BR", "de-DE");
        Assert.Equal("Valor 3", model.BindMessages(language).Tr("billing.Total", 3));
        var report = new Report(model, source.DataSources).WithLanguage(language);
        using var prepared = await report.PrepareAsync();
        using var package = new MemoryStream();
        RenderedReportFile.SavePackage(prepared, package);
        package.Position = 0;
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ja-JP");
            using var reader = RenderedReportFile.OpenPackage(package);
            Assert.Equal(new DocumentGlobalization("pt-BR", "de-DE"), reader.Globalization);
            var reopened = reader.Materialize();
            Assert.Equal(prepared.Globalization, reopened.Globalization);
            Assert.Contains(reopened.Pages.SelectMany(page => page.Primitives).OfType<DrawTextPrimitive>(),
                item => item.Text == "Fatura");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("<Language>=User!Language</Language>", "RDL_LANGUAGE_EXPRESSION")]
    [InlineData("<Language>bad culture</Language>", "RDL_LANGUAGE_INVALID")]
    [InlineData("<CustomProperties><CustomProperty><Name>omni:Globalization</Name><Value>{}</Value></CustomProperty></CustomProperties>", "RDL_GLOBALIZATION_INVALID")]
    public void ImportXml_UnsupportedGlobalization_ReportsLossBeforeStrictImport(string payload, string diagnostic)
    {
        var xml = $"<Report>{payload}</Report>";
        var definition = new RdlImporter().ImportXml(xml);
        Assert.Contains(diagnostic, definition.Metadata["ImportWarnings"]);
        Assert.Empty(definition.Translations);
        Assert.Throws<RdlMigrationException>(() => new RdlImporter { StrictMode = true }.ImportXml(xml));
    }
}
