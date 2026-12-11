using AngleSharp.Html.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Layout;
using Reporting.Parameters;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Load_FixedParameters_PreparesOnceAndOnlyShowsInspectableValues(bool inspect)
    {
        var report = Sample25_InteractiveSales.BuildSummary();
        int preparations = 0;
        var source = new ReportViewerSource
        {
            Parameters = [new("Region", typeof(string)), new("Store", typeof(string))],
            InitialValues = new Dictionary<string, object?> { ["Region"] = "South", ["Store"] = "Curitiba" },
            FixedValues = new Dictionary<string, FixedReportParameter>
            {
                ["region"] = new("North"), ["Store"] = new("Manaus", ShowInDialog: inspect)
            },
            PrepareAsync = (values, token) =>
            {
                preparations++;
                Assert.Equal("North", values["Region"]);
                Assert.Equal("Manaus", values["Store"]);
                return PrepareSalesAsync(report, values, token);
            }
        };
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source));
        viewer.WaitForAssertion(() => Assert.Single(viewer.FindAll(".page-svg svg")));
        viewer.Render(p => p.Add(v => v.Source, source));
        Assert.Empty(viewer.FindAll("dialog"));
        if (inspect)
        {
            await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
            Assert.Equal("Manaus", viewer.Find("output").TextContent);
            Assert.DoesNotContain("North", viewer.Find("dialog").TextContent);
            Assert.Empty(viewer.FindAll("dialog input, dialog select, dialog button[type=submit]"));
            await viewer.Find("[data-dismiss]").ClickAsync(new MouseEventArgs());
        }
        else
        {
            Assert.Empty(viewer.FindAll(".parameter-trigger"));
        }
        Assert.Equal(1, preparations);
    }

    [Fact]
    public async Task Apply_HiddenFixedParents_ResolvesChildWithHostValues()
    {
        IReadOnlyDictionary<string, object?>? result = null;
        var source = new ReportViewerSource
        {
            Parameters = [
                new("City", typeof(string), AvailableValues:
                    ParameterAvailableValues.FromCascadingQuery("Cities", "Name", "State", "States")),
                new("States", typeof(string), AllowMultiple: true, Hidden: true)
            ],
            InitialValues = new Dictionary<string, object?> { ["States"] = new[] { "Other" } },
            FixedValues = new Dictionary<string, FixedReportParameter> { ["States"] = new(new[] { "A", "B" }) },
            ResolveValuesAsync = (_, values, _) =>
            {
                Assert.Equal(new[] { "A", "B" }, Assert.IsType<string[]>(values["States"]));
                return Task.FromResult<IReadOnlyList<Reporting.Parameters.ParameterValue>>([new("East")]);
            },
            PrepareAsync = (_, _) => throw new InvalidOperationException()
        };
        var dialog = Render<ViewerParameterPanel>(p => p.Add(v => v.Source, source).Add(v => v.OnApply, values => result = values));
        Assert.Single(dialog.FindAll("select"));
        await dialog.Find("select").ChangeAsync(new ChangeEventArgs { Value = "East" });
        await dialog.Find("form").SubmitAsync();
        Assert.Equal("East", result!["City"]);
        Assert.Equal(new[] { "A", "B" }, Assert.IsType<string[]>(result["States"]));
    }

    [Fact]
    public async Task Apply_MixedParameters_BindsFixedParentAndConvertsTypedInputs()
    {
        IReadOnlyDictionary<string, object?>? result = null;
        var fields = new ReportParameter[] {
            new("Company", typeof(int)), new("Store", typeof(string), AvailableValues:
                ParameterAvailableValues.FromCascadingQuery("Stores", "Id", "Company", "Company")),
            new("Day", typeof(DateOnly)), new("Total", typeof(decimal)), new("Moment", typeof(DateTime)),
            new("Tags", typeof(string), AllowMultiple: true), new("Instant", typeof(DateTimeOffset))
        };
        var source = new ReportViewerSource
        {
            Parameters = fields,
            InitialValues = new Dictionary<string, object?> { ["Company"] = 99, ["Day"] = "05/12/2026" },
            FixedValues = new Dictionary<string, FixedReportParameter> { ["Company"] = new(7, true) },
            ParameterGroups = fields.ToDictionary(p => p.Name, p => p.Name is "Company" or "Store" ? "Location" : "Filters"),
            ResolveValuesAsync = (_, values, _) =>
            {
                Assert.Equal(7, values["Company"]);
                return Task.FromResult<IReadOnlyList<Reporting.Parameters.ParameterValue>>([new("A")]);
            },
            PrepareAsync = (_, _) => throw new InvalidOperationException()
        };
        var dialog = Render<ViewerParameterPanel>(p => p.Add(v => v.Source, source).Add(v => v.OnApply, values => result = values));
        Assert.Equal(new[] { "Location", "Filters" }, dialog.FindAll("legend").Select(l => l.TextContent));
        Assert.Equal("2026-12-05", dialog.Find("input[type=date]").GetAttribute("value"));
        await dialog.Find("select").ChangeAsync(new ChangeEventArgs { Value = "A" });
        dialog.Find("input[type=date]").Change("2026-12-05");
        dialog.Find("input[type=datetime-local]").Change("2026-12-05T14:30");
        dialog.Find("input[inputmode=decimal]").Input("123,45");
        dialog.Find("textarea").Input("x\ny\n");
        dialog.Find("input[id$='-Instant']").Input("05/12/2026");
        Assert.True(dialog.Find("button[type=submit]").HasAttribute("disabled"));
        dialog.Find("input[id$='-Instant']").Input("2026-12-05T14:30:00-03:00");
        await dialog.Find("form").SubmitAsync();
        Assert.NotNull(result);
        Assert.Equal(7, result["Company"]);
        Assert.Equal(new DateOnly(2026, 12, 5), result["Day"]);
        Assert.Equal(new DateTime(2026, 12, 5, 14, 30, 0), result["Moment"]);
        Assert.Equal(123.45m, result["Total"]);
        Assert.Equal(TimeSpan.FromHours(-3), Assert.IsType<DateTimeOffset>(result["Instant"]).Offset);
        Assert.Equal(new object?[] { "x", "y" }, result["Tags"]);
        dialog.Find("input[inputmode=decimal]").Input("1.234,56");
        Assert.True(dialog.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Run_HostFixedValues_OverrideDraftAndFollowDetailNavigation()
    {
        var report = Sample25_InteractiveSales.BuildSummary();
        ReportDrillthrough? opened = null;
        var source = new ReportViewerSource
        {
            Parameters = report.Definition.Parameters,
            FixedValues = new Dictionary<string, FixedReportParameter>
            {
                ["Region"] = new("North"), ["CompanyId"] = new(7)
            },
            ResolveValuesAsync = (domain, values, token) =>
                Reporting.DataSources.ParameterValueResolver.ResolveAsync(domain, report.DataSources, values, token),
            PrepareAsync = (values, token) =>
            {
                Assert.Equal("North", values["Region"]);
                Assert.Equal(7, values["CompanyId"]);
                return PrepareSalesAsync(report, values, token);
            }
        };
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source)
            .Add(v => v.OpenDetailAsync, (target, token) =>
            {
                opened = target;
                return PrepareSalesAsync(Sample25_InteractiveSales.BuildDetail(), target.Parameters, token);
            }));
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        var editor = viewer.FindComponent<ViewerParameterPanel>();
        await viewer.InvokeAsync(() => editor.Instance.OnApply.InvokeAsync(new Dictionary<string, object?>
        {
            ["Region"] = "South", ["CompanyId"] = 99, ["Store"] = "Manaus"
        }));
        await viewer.Find(".detail-cell").ClickAsync(new MouseEventArgs());
        Assert.NotNull(opened);
        Assert.Equal(7, opened.Parameters["CompanyId"]);
        Assert.Equal("North", opened.Parameters["Region"]);
    }

    [Fact]
    public async Task Cancel_PendingPreparation_KeepsOriginAndDisposesLateResult()
    {
        var report = Sample25_InteractiveSales.BuildSummary();
        var completion = new TaskCompletionSource<PreparedReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken request = default;
        var source = new ReportViewerSource
        {
            Parameters = [new("Region", typeof(string), DefaultValue: "South")],
            PrepareAsync = (_, token) => { request = token; return completion.Task; }
        };
        using var origin = await PrepareSalesAsync(report, new Dictionary<string, object?>(), default);
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source).Add(v => v.PreparedReport, origin));
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        viewer.Find("dialog input").Input("North");
        var run = viewer.Find("form").SubmitAsync();
        viewer.WaitForAssertion(() => Assert.True(request.CanBeCanceled));
        await viewer.Find("[data-dismiss]").ClickAsync(new MouseEventArgs());
        Assert.True(request.IsCancellationRequested);
        var late = await PrepareSalesAsync(report, new Dictionary<string, object?>(), default);
        completion.SetResult(late);
        await run;
        Assert.Equal(0, late.PageCount);
        Assert.True(origin.PageCount > 0);
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        Assert.Equal("South", ((IHtmlInputElement)viewer.Find("dialog input")).Value);
    }
}
