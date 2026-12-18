using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Authoring;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Designer.Blazor.Features.Creation;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output.Pdf;
using Reporting.Paper;
using Reporting.Samples.OrderTemplates;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests.Features.Creation;

public sealed class ExternalTemplateTests : BunitContext
{
    private static readonly DataSourceDefinition Sales = new("Sales", Fields: new([
        new("Product", typeof(string)), new("Amount", typeof(decimal))]));
    private static readonly ReportDefinition Schema = ReportDefinition.Empty("Source") with { DataSources = new([Sales]) };
    private static ReportBlueprint Plan => ReportBlueprint.Suggest("Order form", ReportTemplate.Tabular, PageSetup.A4Portrait, Sales);
    private static Dictionary<string, string> Values => new() { ["number"] = "SO-843", ["approval"] = "False" };

    public ExternalTemplateTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Catalog_DuplicateGeneratorId_RejectsBothAndKeepsBuiltIns()
    {
        Services.AddSingleton<IReportWizard, SalesOrderWizard>();
        Services.AddSingleton<IReportWizard, SalesOrderWizard>();
        var view = Render<ReportGallery>();
        Assert.Contains("sales.order", view.Find("[role=alert]").TextContent);
        Assert.Empty(view.FindAll("[data-template=Custom]"));
        Assert.Equal(8, view.FindAll(".gallery button").Count);
    }

    [Fact]
    public void Create_SameTitleDifferentOrigins_MatchesCodeFirstWithoutSharingInputs()
    {
        Services.AddSingleton<IReportTemplateProvider, PurchaseOrderTemplates>();
        Services.AddSingleton<IReportWizard, SalesOrderWizard>();
        ReportDefinition? created = null;
        var view = Render<NewReportWizard>(p => p.Add(x => x.Schema, Schema)
            .Add(x => x.Create, result => { created = result; }));
        Assert.Contains("Purchasing", view.Find("[data-template-id='purchasing.order']").TextContent);
        view.Find("[data-template-id='sales.order']").Click();
        view.Find(".dlg-foot .primary").Click();
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.Null(created);
        Assert.Contains("Order number", view.Find("[role=alert]").TextContent);
        view.Find("[data-wizard-option=number] input").Change("SO-843");
        view.Find("[data-wizard-option=approval] input").Change(false);
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.NotNull(created);
        var expected = ReportBuilder.FromWizard(new SalesOrderWizard(), Plan, Schema, Values, new DataSourceRegistry());
        Assert.Equal(Header(expected.Definition), Header(created));
        Assert.Equal("Order form · SO-843", Assert.Single(Header(created)));
        Assert.Equal(Expressions(expected.Definition), Expressions(created));
        var fresh = new SalesOrderWizard().Create(Plan, Schema, new Dictionary<string, string> { ["number"] = "SO-844" });
        Assert.Equal(2, Header(fresh).Length);
        Assert.DoesNotContain("843", Header(fresh)[0]);
    }

    [Fact]
    public void Create_NonNumericSelection_BlocksBothAuthoringPaths()
    {
        Services.AddSingleton<IReportWizard, SalesOrderWizard>();
        var view = Render<NewReportWizard>(p => p.Add(x => x.Schema, Schema));
        view.Find("[data-template-id='sales.order']").Click();
        view.FindAll(".field input")[1].Change(false);
        Assert.True(view.Find(".dlg-foot .primary").HasAttribute("disabled"));
        Assert.Contains("numeric", view.Find("[role=alert]").TextContent);
        Assert.Throws<ArgumentException>(() => ReportBuilder.FromWizard(new SalesOrderWizard(),
            Plan with { Fields = ["Product"] }, Schema, Values, new DataSourceRegistry()));
    }

    [Theory]
    [InlineData("number", "  ")]
    [InlineData("approval", "unknown")]
    [InlineData("unexpected", "value")]
    public void FromWizard_InvalidOption_RejectsBeforeGeneration(string key, string value)
    {
        var options = Values;
        options[key] = value;
        var error = Assert.Throws<ArgumentException>(() => ReportBuilder.FromWizard(
            new SalesOrderWizard(), Plan, Schema, options, new DataSourceRegistry()));
        Assert.Equal(key, error.ParamName);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Reopen_WithoutProvider_EditsAndExportsIndependentNativeReport(bool ready, bool json)
    {
        var registry = new DataSourceRegistry();
        static EnumerableDataSource<T> Source<T>(params T[] rows) => new("Sales", rows);
        registry.Register(Source(new { Product = "Pencil", Amount = 3.50m }));
        var original = ready
            ? ReportBuilder.FromTemplate(new PurchaseOrderTemplates().Templates.Single(), registry)
            : ReportBuilder.FromWizard(new SalesOrderWizard(), Plan, Schema, Values, registry);
        var state = new DesignerState();
        state.LoadDefinition(original.Definition);
        var bytes = json ? state.SaveOmniJson() : state.SavePackage();
        IReportSerializer serializer = json ? new OmniJsonSerializer() : new OmniPackageSerializer();
        var reopened = new DesignerState();
        reopened.LoadDefinition(serializer.LoadFromBytes(bytes));
        var title = Header(original.Definition)[0];
        reopened.Report.AllElements().First(item => item.Text == title).Text = "Reviewed";
        Assert.Equal(title, Header(state.BuildDefinition())[0]);
        var edited = serializer.LoadFromBytes(json ? reopened.SaveOmniJson() : reopened.SavePackage());
        Assert.Equal("Reviewed", Header(edited)[0]);
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = edited,
            DataSources = registry
        });
        var text = prepared.GetPage(0).Primitives.OfType<DrawTextPrimitive>().Select(item => item.Text).ToArray();
        Assert.Contains("Reviewed", text);
        if (!ready) Assert.Contains("Pencil", text);
        using var output = new MemoryStream();
        new SkiaPdfExporter().Export(prepared.ToRenderedReport(), output);
        Assert.True(output.ToArray().AsSpan().StartsWith("%PDF"u8));
    }

    private static string[] Header(ReportDefinition report) =>
        report.ReportHeader!.Elements.OfType<LabelElement>().Select(item => item.Text).ToArray();

    private static string[] Expressions(ReportDefinition report) =>
        report.Detail.Elements.OfType<TextBoxElement>().Select(item => item.Expression).ToArray();
}
