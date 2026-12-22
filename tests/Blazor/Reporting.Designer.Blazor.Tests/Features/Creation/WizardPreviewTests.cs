using Bunit;
using Reporting.Authoring;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Designer.Blazor.Features.Creation;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Parameters;
using Xunit;

namespace Reporting.Designer.Blazor.Tests.Features.Creation;

public sealed class WizardPreviewTests : BunitContext
{
    private static readonly DataSourceDefinition Sales = new("Sales", Fields: new([new("Name", typeof(string))]));
    private static readonly ReportDefinition Schema = ReportDefinition.Empty("Sales") with { DataSources = new([Sales]) };

    public WizardPreviewTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private static DataSourceRegistry Registry(int count, Action? read = null)
    {
        var registry = new DataSourceRegistry();
        var rows = Enumerable.Range(1, count).Select(index =>
        {
            read?.Invoke();
            return new { Name = $"Item {index}" };
        });
        static EnumerableDataSource<T> Source<T>(IEnumerable<T> items) => new("Sales", items);
        registry.Register(Source(rows));
        return registry;
    }

    private static Task<PreparedReport> Prepare(ReportDefinition definition, DataSourceRegistry registry) =>
        new ReportPaginator().PrepareAsync(new PaginationRequest { Definition = definition, DataSources = registry });

    [Fact]
    public async Task Wrap_HundredThousandRows_StopsAtBoundaryAndPreservesCodeFirstDefinition()
    {
        var reads = 0;
        var registry = Registry(100_000, () => reads++);
        var session = new PreviewDataSession(10);
        var plan = ReportBlueprint.Suggest("Test", ReportTemplate.Tabular, PageSetup.A4Portrait, Sales);
        var preview = ReportBuilder.FromBlueprint(plan, Schema, session.Wrap(registry));
        using var sample = await Prepare(preview.Definition, preview.DataSources);
        Assert.Equal(10, reads);
        Assert.True(session.ReachedLimit);
        Assert.Equal(10, session.Counts["Sales"]);
        var final = ReportBuilder.FromBlueprint(plan, Schema, Registry(10));
        using var document = await Prepare(final.Definition, final.DataSources);
        static string[] Text(PreparedReport report) =>
            report.GetPage(0).Primitives.OfType<DrawTextPrimitive>().Select(item => item.Text).ToArray();
        Assert.Equal(Text(document), Text(sample));
        Assert.Contains("Item 10", Text(sample));
        Assert.NotSame(registry.Get("Sales"), preview.DataSources.Get("Sales"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Preview_UnavailableCredentials_RespectsHostCreationPolicy(bool allow)
    {
        var view = Render<NewReportWizard>(p => p.Add(x => x.Schema, Schema)
            .Add(x => x.Policy, new WizardPreviewPolicy(5, false, allow))
            .Add(x => x.Prepare, (_, _) => throw new UnauthorizedAccessException("private details")));
        view.Find("[data-template=Tabular]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".dlg-foot .primary").Click();
        view.WaitForAssertion(() => Assert.Contains("Credentials unavailable", view.Find("[role=alert]").TextContent));
        Assert.DoesNotContain("private details", view.Markup);
        Assert.Empty(view.FindAll(".full"));
        Assert.Equal(!allow, view.Find(".dlg-foot .primary").HasAttribute("disabled"));
    }

    [Fact]
    public void Preview_RequiredParameter_BlocksUntilProvidedAndAllowsCancellation()
    {
        var schema = Schema with { Parameters = new([new ReportParameter("Store", typeof(string))]) };
        var view = Render<NewReportWizard>(p => p.Add(x => x.Schema, schema)
            .Add(x => x.Prepare, (_, _) => throw new InvalidOperationException()));
        view.Find("[data-template=Tabular]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".dlg-foot .primary").Click();
        Assert.True(view.Find(".dlg-foot .primary").HasAttribute("disabled"));
        Assert.Empty(view.FindAll(".pp-remember"));
        view.Find(".dlg-foot button").Click();
        Assert.NotNull(view.Find(".sample"));
    }

    [Fact]
    public async Task Preview_EmptySource_DisablesFinishWhenDataRequired()
    {
        var view = Render<NewReportWizard>(p => p.Add(x => x.Schema, Schema)
            .Add(x => x.Policy, new WizardPreviewPolicy(5, true, false))
            .Add(x => x.Prepare, (input, _) => Prepare(input.Definition, input.Session.Wrap(Registry(0)))));
        view.Find("[data-template=Tabular]").Click();
        view.Find(".dlg-foot .primary").Click();
        await view.Find(".dlg-foot .primary").ClickAsync(new());
        Assert.Contains("no rows", view.Find(".sample-status").TextContent);
        Assert.True(view.Find(".dlg-foot .primary").HasAttribute("disabled"));
    }

    [Fact]
    public void Create_InvalidFilterField_BlocksDirectCreationAndPreview()
    {
        var view = Render<NewReportWizard>(p => p.Add(x => x.Schema, Schema)
            .Add(x => x.Create, _ => throw new InvalidOperationException()));
        view.Find("[data-template=Tabular]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".filter-row input").Change("Fields.Missing > 0");
        view.FindAll(".dlg-foot button")[2].Click();
        Assert.Contains("Missing", view.Find("[role=alert]").TextContent);
        view.Find(".dlg-foot .primary").Click();
        Assert.Empty(view.FindAll(".review"));
    }

    [Fact]
    public void Preview_FullRunReachesPaginationLimit_AllowsSampleRetryWithSameDefinition()
    {
        ReportDefinition? created = null;
        ReportDefinition? prepared = null;
        var view = Render<NewReportWizard>(p => p.Add(x => x.Schema, Schema)
            .Add(x => x.Policy, new WizardPreviewPolicy(1, true, false))
            .Add(x => x.Create, definition => { created = definition; })
            .Add(x => x.Prepare, (input, _) =>
            {
                prepared = input.Definition;
                return new ReportPaginator().PrepareAsync(new PaginationRequest
                {
                    Definition = input.Definition,
                    Limits = new PaginationLimits { MaxSourceRows = 1 },
                    DataSources = input.Session.Wrap(Registry(2))
                });
            }));
        view.Find("[data-template=Tabular]").Click();
        view.Find(".dlg-foot .primary").Click();
        view.Find(".dlg-foot .primary").Click();
        view.WaitForAssertion(() => Assert.Contains("Sample limit reached", view.Find(".sample-status").TextContent));
        view.Find(".full").Click();
        view.WaitForAssertion(() => Assert.Contains("Preview limit", view.Find("[role=alert]").TextContent));
        Assert.True(view.Find(".dlg-foot .primary").HasAttribute("disabled"));
        view.Find(".sample").Click();
        view.WaitForAssertion(() => Assert.Contains("Sample limit reached", view.Find(".sample-status").TextContent));
        view.WaitForAssertion(() => Assert.False(view.Find(".dlg-foot .primary").HasAttribute("disabled")));
        view.Find(".dlg-foot .primary").Click();
        view.WaitForAssertion(() => Assert.NotNull(created));
        Assert.Same(prepared, created);
    }

    [Fact]
    public async Task Preview_CancelThenRetry_DiscardsLateResult()
    {
        var pending = new TaskCompletionSource<PreparedReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var view = Render<NewReportWizard>(p => p.Add(x => x.Schema, Schema)
            .Add(x => x.Prepare, (input, _) => ++calls == 1 ? pending.Task :
                Prepare(input.Definition, input.Session.Wrap(Registry(2)))));
        view.Find("[data-template=Tabular]").Click();
        view.Find(".dlg-foot .primary").Click();
        var run = view.Find(".dlg-foot .primary").ClickAsync(new());
        await view.WaitForAssertionAsync(() => Assert.Equal(1, calls), TimeSpan.FromSeconds(10));
        view.Find(".stop").Click();
        view.Find(".sample").Click();
        await view.WaitForAssertionAsync(() => Assert.Contains("Sales: 2", view.Find(".sample-status").TextContent),
            TimeSpan.FromSeconds(10));
        using var late = await Prepare(ReportDefinition.Empty("Late"), Registry(1));
        pending.SetResult(late);
        await run;
        Assert.Throws<ObjectDisposedException>(() => late.GetPage(0));
        Assert.Contains("Sales: 2", view.Find(".sample-status").TextContent);
    }
}
