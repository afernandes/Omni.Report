using Bunit;
using Reporting.Authoring;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.Designer.Blazor.Features.Creation;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Paper;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests.Features.Creation;

public sealed class NewReportWizardTests : BunitContext
{
    private static readonly DataSourceDefinition Sales = new("Sales", Fields: new([
        new("Store", typeof(string)), new("Month", typeof(string)),
        new("Amount", typeof(decimal), "Net price"), new("Notes", typeof(string))]));
    private static readonly ReportDefinition Schema = ReportDefinition.Empty("Original") with { DataSources = new([Sales]) };

    public NewReportWizardTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void AddSource_OverlappingNames_StartsWithTheNewProjection()
    {
        var view = Render<NewReportWizard>(parameters => parameters.Add(p => p.Schema, Schema));
        view.Find("[data-template=Tabular]").Click();
        view.Find(".add-source").Click();
        view.Find(".source-choices button").Click();
        view.Find(".source-flow textarea").Input("""[{"Code":"001","Amount":12.50,"Product":"Tea"}]""");
        view.FindAll(".source-flow .source-actions button").Last().Click();
        view.Find(".source-apply").Click();
        Assert.Equal(3, view.FindAll(".creation input[type=checkbox]:checked").Count);
    }

    [Fact]
    public void Create_Tabular_UsesSameFieldsAndCaptionsAsCodeFirst()
    {
        ReportDefinition? created = null;
        var view = Render<NewReportWizard>(parameters => parameters.Add(p => p.Schema, Schema)
            .Add(p => p.Create, value => { created = value; }));
        Assert.Equal(8, view.FindAll(".gallery button").Count);
        view.Find("[data-template=Tabular]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.NotNull(created);
        var blueprint = ReportBlueprint.Suggest(created.Name, ReportTemplate.Tabular, created.PageSetup, Sales);
        var report = ReportBuilder.FromBlueprint(blueprint, Schema, new DataSourceRegistry());
        static string[] Expressions(ReportDefinition model) =>
            model.Detail!.Elements.OfType<TextBoxElement>().Select(e => e.Expression).ToArray();
        Assert.Equal(Expressions(report.Definition), Expressions(created));
        Assert.Contains("{Fields.Amount}", Expressions(created));
        Assert.Equal("Net price", Assert.IsType<LabelElement>(created.PageHeader!.Elements[2]).Text);
    }

    [Fact]
    public void Validate_TextMeasure_ShowsSameDiagnosticAndAllowsCount()
    {
        ReportDefinition? created = null;
        var view = Render<NewReportWizard>(parameters => parameters.Add(p => p.Schema, Schema)
            .Add(p => p.Create, value => { created = value; }));
        view.Find("[data-template=Matrix]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".matrix-value select").Change("Notes");
        view.FindAll(".dlg-foot button")[2].Click();
        var invalid = ReportBlueprint.Suggest("Matrix", ReportTemplate.Matrix, PageSetup.A4Portrait, Sales) with { Total = "Notes" };
        var issue = Assert.Single(invalid.Validate([Sales]));
        Assert.Equal(string.Format(issue.Message, issue.Field), view.Find(".matrix-value [role=alert]").TextContent);
        Assert.Null(created);
        view.FindAll(".matrix-value select")[1].Change("Count");
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.NotNull(created);
    }

    [Fact]
    public void Preview_ProviderFailure_LeavesChoicesAndCreationAvailable()
    {
        ReportDefinition? created = null;
        var view = Render<NewReportWizard>(parameters => parameters.Add(p => p.Schema, Schema)
            .Add(p => p.Prepare, (_, _) => throw new InvalidOperationException("Provider details"))
            .Add(p => p.Create, value => { created = value; }));
        view.Find("[data-template=Tabular]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".dlg-foot .primary").Click();
        view.WaitForAssertion(() => Assert.Equal("Preview failed", view.Find("[role=alert]").TextContent));
        Assert.DoesNotContain("Provider details", view.Markup);
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.NotNull(created);
    }

    [Fact]
    public void Create_EmptyCatalogAndRestrictedHost_DisablesDataEntryAndLeavesBlankAvailable()
    {
        var state = new DesignerState();
        state.LoadDefinition(ReportDefinition.Empty("Empty"));
        Assert.Empty(state.DataSources);
        var view = Render<NewReportWizard>(parameters => parameters.Add(p => p.Schema, state.BuildDefinition())
            .Add(p => p.AllowAddSource, false));
        view.Find("[data-template=Tabular]").Click();
        Assert.Empty(view.FindAll(".add-source"));
        Assert.True(view.Find(".dlg-foot .primary").HasAttribute("disabled"));
        view.FindAll(".dlg-foot button")[1].Click();
        view.Find("[data-template=Blank]").Click();
        Assert.False(view.Find(".dlg-foot .primary").HasAttribute("disabled"));
    }

    [Fact]
    public void Create_NestedList_MatchesCodeFirstLayoutAndTotals()
    {
        ReportDefinition? created = null;
        var view = Render<NewReportWizard>(parameters => parameters.Add(p => p.Schema, Schema)
            .Add(p => p.Create, value => { created = value; }));
        view.Find("[data-template=Grouped]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".key-list > button").Click();
        view.FindAll(".key-list > button")[1].Click();
        view.FindAll(".key-line select")[2].Change("Amount");
        view.Find(".row-count input").Change(true);
        view.Find(".column-options input").Change("Branch");
        view.Find(".column-options input[type=number]").Change("42");
        view.Find(".column-options select").Change("Right");
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.NotNull(created);
        var plan = ReportBlueprint.Suggest(created.Name, ReportTemplate.Grouped, created.PageSetup, Sales)
            .WithColumns(new("Store", "Branch", WidthMm: 42, Alignment: Reporting.Styling.HorizontalAlignment.Right),
                new("Month"), new("Amount"), new("Notes"))
            .GroupBy(new("Store"), new("Month")).OrderBy(new BlueprintKey("Amount")).WithRowCount();
        var expected = ReportBuilder.FromBlueprint(plan, Schema, new DataSourceRegistry()).Definition;
        Assert.Equal(expected.Detail.SortExpressions, created.Detail.SortExpressions);
        Assert.Equal(expected.Groups.Select(g => g.GroupExpression), created.Groups.Select(g => g.GroupExpression));
        var first = Assert.IsType<LabelElement>(created.PageHeader!.Elements[0]);
        Assert.Equal("Branch", first.Text);
        Assert.Equal(expected.PageHeader!.Elements[0].Bounds, first.Bounds);
        Assert.Equal(Reporting.Styling.HorizontalAlignment.Right, first.Style.HorizontalAlignment);
        Assert.Equal("Total: {CountRows()}", Assert.IsType<TextBoxElement>(created.ReportFooter!.Elements[0]).Expression);
    }

    [Fact]
    public void Create_MatrixWithTwoValues_MatchesCodeFirstAndReopensWithBothTitles()
    {
        ReportDefinition? created = null;
        var view = Render<NewReportWizard>(parameters => parameters.Add(p => p.Schema, Schema)
            .Add(p => p.Create, value => { created = value; }));
        view.Find("[data-template=Matrix]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".matrix-value input").Change("Revenue");
        view.FindAll(".matrix-value input")[1].Change("C2");
        view.Find(".add-value").Click();
        view.FindAll(".matrix-value input")[2].Change("Orders");
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.NotNull(created);
        var plan = ReportBlueprint.Suggest(created.Name, ReportTemplate.Matrix, created.PageSetup, Sales)
            .WithMatrix([new("Store")], [new("Month")],
                new("Amount", "Revenue", Format: "C2"), new(null, "Orders", TablixAggregation.Count));
        var expected = ReportBuilder.FromBlueprint(plan, Schema, new DataSourceRegistry()).Definition;
        var state = new DesignerState();
        state.LoadDefinition(created);
        var reopened = new Reporting.Serialization.OmniPackageSerializer().LoadFromBytes(state.SavePackage());
        var table = Assert.IsType<TablixElement>(Assert.Single(reopened.Detail.Elements));
        var reference = Assert.IsType<TablixElement>(Assert.Single(expected.Detail.Elements));
        Assert.Equal(reference.RowGroups, table.RowGroups);
        Assert.Equal(reference.ColumnGroups, table.ColumnGroups);
        Assert.Equal(reference.MinColumnWidth, table.MinColumnWidth);
        Assert.Equal(reference.GetMeasureCells().Select(cell => cell.MeasureTitle), table.GetMeasureCells().Select(cell => cell.MeasureTitle));
        Assert.Equal("C2", table.GetMeasureCells()[0].Content!.Style.Format);
        Assert.Equal("Count(1)", Assert.IsType<TextBoxElement>(table.GetMeasureCells()[1].Content).Expression);
    }

    [Theory]
    [InlineData(ReportTemplate.Labels)]
    [InlineData(ReportTemplate.Thermal)]
    [InlineData(ReportTemplate.Invoice)]
    public void Create_BusinessTemplate_MatchesCodeFirstAndPreservesNamedStyles(ReportTemplate template)
    {
        ReportDefinition? created = null;
        var view = Render<NewReportWizard>(parameters => parameters.Add(p => p.Schema, Schema)
            .Add(p => p.Create, value => { created = value; }));
        view.Find($"[data-template={template}]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".presentation").Change("Compact");
        var plan = ReportBlueprint.Suggest("Document", template, PageSetup.A4Portrait, Sales);
        if (template == ReportTemplate.Labels)
        {
            view.FindAll(".stock-presets button")[1].Click();
            Assert.Equal(24, view.FindAll(".sheet-scale rect").Count);
            plan = plan.WithLabels(LabelStock.ThreeByEight);
        }
        else if (template == ReportTemplate.Thermal)
        {
            view.Find(".roll-width").Change("58");
            plan = plan.WithReceipt(58);
        }
        else
        {
            view.Find(".invoice-reference").Change("INV-100");
            plan = plan.WithInvoice(null, "INV-100", null);
        }
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.NotNull(created);
        if (template == ReportTemplate.Invoice) plan = plan with { Page = created.PageSetup };
        plan = plan.WithIdentity(new(Presentation: ReportPresentation.Compact));
        var expected = ReportBuilder.FromBlueprint(plan, Schema, new DataSourceRegistry()).Definition;
        var state = new DesignerState();
        state.LoadDefinition(created);
        var reopened = new OmniPackageSerializer().LoadFromBytes(state.SavePackage());
        Assert.Equal(expected.PageSetup, reopened.PageSetup);
        Assert.Equal(expected.NamedStyles, reopened.NamedStyles);
        Assert.Equal(expected.Detail.Height, reopened.Detail.Height);
        Assert.Equal(expected.Detail.Elements.Select(e => e.Bounds), reopened.Detail.Elements.Select(e => e.Bounds));
        Assert.Equal(expected.Detail.Elements.Select(e => e.Style.BasedOn), reopened.Detail.Elements.Select(e => e.Style.BasedOn));
        if (template == ReportTemplate.Invoice)
            Assert.Contains(reopened.ReportHeader!.Elements, e => e is LabelElement { Text: "INV-100" });
    }

    [Fact]
    public void Build_LogoInLabelStock_PreservesEmbeddedLogoAndRejectsOverlap()
    {
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        var plan = ReportBlueprint.Suggest("Labels", ReportTemplate.Labels, PageSetup.A4Portrait, Sales)
            .WithLabels(LabelStock.ThreeByEight)
            .WithIdentity(new("Verdana", Presentation: ReportPresentation.Economical, Logo: new(png)));
        var model = plan.BuildFrom(Schema);
        var state = new DesignerState();
        state.LoadDefinition(model);
        var reopened = new OmniPackageSerializer().LoadFromBytes(state.SavePackage());
        var image = Assert.IsType<ImageElement>(reopened.Detail.Elements[0]);
        Assert.Equal(png, image.InlineData.ToArray());
        Assert.Null(reopened.NamedStyles["Heading"].BackgroundColor);
        Assert.Equal("Verdana", reopened.NamedStyles["Body"].Font!.Family);
        var invalid = plan.WithLabels(LabelStock.ThreeByEight with { Height = Reporting.Geometry.Unit.FromMm(18) });
        Assert.Contains(invalid.Validate([Sales]), issue => issue.Code == "labels.invalid");
    }
}
