using System.Globalization;
using AngleSharp.Html.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Reporting.CodeFirst;
using Reporting.DataSources;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Parameters;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Theory]
    [InlineData("150")]
    [InlineData("FitPage")]
    public async Task OpenDetail_FilteredMatrix_RestoresPageZoomAndAppliedDocument(string zoom)
    {
        var summary = Sample25_InteractiveSales.BuildSummary();
        var detail = Sample25_InteractiveSales.BuildDetail();
        PreparedReport? overview = null;
        PreparedReport? lines = null;
        ReportDrillthrough? opened = null;
        var source = new ReportViewerSource
        {
            Parameters = summary.Definition.Parameters,
            ResolveValuesAsync = (domain, values, token) => ParameterValueResolver.ResolveAsync(domain, summary.DataSources, values, token),
            PrepareAsync = async (values, token) => overview = await PrepareSalesAsync(summary, values, token)
        };
        var printer = new RecordingReportPrinter();
        byte[] pdfBytes = [];
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source).Add(v => v.Printer, printer)
            .Add(v => v.OpenDetailAsync, async (target, token) =>
            {
                opened = target;
                return lines = await PrepareSalesAsync(detail, target.Parameters, token);
            })
            .Add(v => v.OnExported, args => { pdfBytes = args.Bytes; args.HandledByHost = true; }));
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        viewer.WaitForAssertion(() => Assert.False(viewer.Find("button[type=submit]").HasAttribute("disabled")));
        await viewer.Find(".parameter-field select").ChangeAsync(new ChangeEventArgs { Value = "North" });
        Assert.Equal(new[] { "", "Belem", "Manaus" }, viewer.FindAll(".parameter-field select")[1]
            .QuerySelectorAll("option").Select(option => option.GetAttribute("value")));
        Assert.True(viewer.Find("button[type=submit]").HasAttribute("disabled"));
        await viewer.FindAll(".parameter-field select")[1].ChangeAsync(new ChangeEventArgs { Value = "Manaus" });
        await viewer.Find("form").SubmitAsync();
        Assert.NotNull(overview);
        Assert.True(overview.PageCount > 1);
        viewer.Find(".page-input").Change("2");
        viewer.Find(".zoom-select").Change(zoom);
        string? snapshot = viewer.Find(".page-svg svg").TextContent;
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        viewer.WaitForAssertion(() => Assert.False(viewer.Find("button[type=submit]").HasAttribute("disabled")));
        await viewer.Find(".parameter-field select").ChangeAsync(new ChangeEventArgs { Value = "South" });
        await viewer.Find("[data-dismiss]").ClickAsync(new MouseEventArgs());
        await viewer.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        using (var pdf = PdfDocument.Open(pdfBytes))
        {
            Assert.Equal(overview.PageCount, pdf.NumberOfPages);
            Assert.Contains("Manaus", pdf.GetPage(1).Text);
        }
        var cell = overview.GetPage(1).Primitives.OfType<DrawTextPrimitive>().First(t => t.Drillthrough is not null);
        await viewer.Find(".detail-cell").ClickAsync(new MouseEventArgs());
        Assert.NotNull(opened);
        Assert.Equal(Sample25_InteractiveSales.DetailName, opened.ReportName);
        Assert.Equal("Manaus", opened.Parameters["Store"]);
        Assert.Equal("North", opened.Parameters["Region"]);
        var product = ((string)opened.Parameters["Product"]!)[1..];
        var period = ((string)opened.Parameters["Period"]!)[1..];
        await viewer.Find("button[title=Print]").ClickAsync(new MouseEventArgs());
        Assert.Equal(Sample25_InteractiveSales.DetailName, printer.Document!.Name);
        await viewer.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        using (var pdf = PdfDocument.Open(pdfBytes))
        {
            var words = pdf.GetPage(1).GetWords().Select(w => w.Text).ToArray();
            Assert.Equal(new[] { $"Manaus-{product}-{period}-1", $"Manaus-{product}-{period}-2" },
                words.Where(w => w.StartsWith("Manaus-", StringComparison.Ordinal)));
            var amounts = words.Where(w => decimal.TryParse(w, CultureInfo.InvariantCulture, out _))
                .Select(w => decimal.Parse(w, CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(2, amounts.Length);
            Assert.Equal(cell.SemanticValue, amounts.Sum());
        }
        viewer.Find(".detail-navigation button").Click();
        Assert.Equal(0, lines!.PageCount);
        Assert.Equal("2", viewer.Find(".page-input").GetAttribute("value"));
        Assert.Equal(zoom, ((IHtmlSelectElement)viewer.Find(".zoom-select")).Value);
        Assert.Equal(snapshot, viewer.Find(".page-svg svg").TextContent);
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        viewer.WaitForAssertion(() => Assert.Equal("Manaus", ((IHtmlSelectElement)viewer.FindAll(".parameter-field select")[1]).Value));
        await viewer.Find(".parameter-field select").ChangeAsync(new ChangeEventArgs { Value = "South" });
        await viewer.FindAll(".parameter-field select")[1].ChangeAsync(new ChangeEventArgs { Value = "Londrina" });
        var previous = overview;
        await viewer.Find("form").SubmitAsync();
        Assert.Equal(0, previous.PageCount);
        await DisposeComponentsAsync();
        Assert.Equal(0, overview.PageCount);
    }

    [Fact]
    public void Apply_InvalidInputAndMultipleValues_PassesTypedValuesAndHiddenDefaults()
    {
        IReadOnlyDictionary<string, object?>? applied = null;
        var panel = Render<ViewerParameterPanel>(p => p.Add(v => v.Source, new ReportViewerSource
        {
            Parameters = [
                new("Count", typeof(int)), new("Ids", typeof(int), AllowMultiple: true),
                new("Tenant", typeof(int), DefaultValue: 42, Hidden: true),
                new ReportParameter("Day", typeof(DateTime)) { DefaultValueExpression = "Today()" }
            ],
            PrepareAsync = (_, _) => throw new InvalidOperationException()
        }).Add(v => v.OnApply, values => { applied = values; }));
        panel.Find("input").Change("wrong");
        panel.Find("textarea").Input("7\n8");
        Assert.True(panel.Find("button[type=submit]").HasAttribute("disabled"));
        Assert.Contains("Enter a valid value", panel.Markup);
        panel.Find("input").Change("2");
        panel.Find("form").Submit();
        Assert.NotNull(applied);
        Assert.Equal(2, applied["Count"]);
        Assert.Equal(new object?[] { 7, 8 }, Assert.IsType<object?[]>(applied["Ids"]));
        Assert.Equal(42, applied["Tenant"]);
        Assert.False(applied.ContainsKey("Day"));
    }

    [Fact]
    public async Task ResolveValues_ObsoleteFailure_KeepsLatestOptionsAndSupportsRetry()
    {
        var obsolete = new TaskCompletionSource<IReadOnlyList<Reporting.Parameters.ParameterValue>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken oldRequest = default;
        bool fail = true;
        var source = new ReportViewerSource
        {
            Parameters = [
                new("Region", typeof(string), DefaultValue: "A"),
                new("Store", typeof(string), AvailableValues: ParameterAvailableValues.FromCascadingQuery("Stores", "Store", "Region", "Region"))
            ],
            PrepareAsync = (_, _) => throw new InvalidOperationException(),
            ResolveValuesAsync = (_, values, token) =>
            {
                if (Equals(values["Region"], "A"))
                {
                    oldRequest = token;
                    return obsolete.Task;
                }
                if (fail) throw new InvalidOperationException("Store lookup unavailable.");
                return Task.FromResult<IReadOnlyList<Reporting.Parameters.ParameterValue>>([new("B1")]);
            }
        };
        var panel = Render<ViewerParameterPanel>(p => p.Add(v => v.Source, source));
        await panel.Find("input").ChangeAsync(new ChangeEventArgs { Value = "B" });
        Assert.True(oldRequest.IsCancellationRequested);
        Assert.Single(panel.FindAll("[role=alert]"));
        fail = false;
        await panel.Find("button[type=button]").ClickAsync(new MouseEventArgs());
        obsolete.SetException(new InvalidOperationException("Late lookup failure."));
        await panel.InvokeAsync(() => Task.CompletedTask);
        Assert.Empty(panel.FindAll("[role=alert]"));
        Assert.Contains(panel.FindAll("select option"), option => option.GetAttribute("value") == "B1");
        Assert.True(panel.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Prepare_FailedExecutionOrDetail_KeepsCurrentDocumentAndCanRetry()
    {
        var report = Sample25_InteractiveSales.BuildSummary();
        using var borrowed = await PrepareSalesAsync(report, new Dictionary<string, object?>(), default);
        bool fail = true;
        var source = new ReportViewerSource
        {
            Parameters = [new("Region", typeof(string), DefaultValue: "South")],
            PrepareAsync = (values, token) => fail ? throw new InvalidOperationException("Unavailable.")
                : PrepareSalesAsync(report, values, token)
        };
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source).Add(v => v.PreparedReport, borrowed)
            .Add(v => v.OpenDetailAsync, (_, _) => throw new InvalidOperationException("Unavailable.")));
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        var original = viewer.Find(".page-svg svg").TextContent;
        await viewer.Find("form").SubmitAsync();
        Assert.Contains("Could not apply", viewer.Find("[role=alert]").TextContent);
        Assert.Equal(original, viewer.Find(".page-svg svg").TextContent);
        await viewer.Find("[data-dismiss]").ClickAsync(new MouseEventArgs());
        await viewer.Find(".detail-cell").ClickAsync(new MouseEventArgs());
        Assert.Contains("Could not open", viewer.Find("[role=alert]").TextContent);
        Assert.Empty(viewer.FindAll(".detail-navigation"));
        Assert.Equal(original, viewer.Find(".page-svg svg").TextContent);
        fail = false;
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        await viewer.Find("form").SubmitAsync();
        Assert.Empty(viewer.FindAll("[role=alert]"));
        Assert.True(borrowed.PageCount > 0);
    }

    [Fact]
    public async Task GoBack_TwoSectionsOnSamePage_RestoresChosenSectionOfBorrowedReport()
    {
        var report = Sample25_InteractiveSales.BuildSummary();
        var rendered = await report.PaginateAsync();
        var page = rendered.Pages[1];
        var bookmarked = page with
        {
            Primitives = new([.. page.Primitives, new DrawRectanglePrimitive { BookmarkId = "bm-First" },
                new DrawRectanglePrimitive { BookmarkId = "bm-Second" }])
        };
        var origin = rendered with { Pages = new([rendered.Pages[0], bookmarked]) };
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, origin)
            .Add(v => v.Options, new ReportViewerOptions { UseCompactSectionPicker = true })
            .Add(v => v.OpenDetailAsync, (target, token) =>
                PrepareSalesAsync(Sample25_InteractiveSales.BuildDetail(), target.Parameters, token)));
        viewer.Find(".section-select").Change("1");
        await viewer.Find(".detail-cell").ClickAsync(new MouseEventArgs());
        Assert.Empty(viewer.FindAll(".section-select"));
        await viewer.Find(".detail-navigation button").ClickAsync(new MouseEventArgs());
        Assert.Equal("2", viewer.Find(".page-input").GetAttribute("value"));
        Assert.Equal("Second", viewer.Find(".section-target").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Apply_SourceReplacedWhilePreparing_DiscardsLateDocumentAndKeepsBorrowedInput()
    {
        var pending = new TaskCompletionSource<PreparedReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken request = default;
        var source = new ReportViewerSource
        {
            Parameters = [new("Store", typeof(string), DefaultValue: "Curitiba")],
            PrepareAsync = (_, token) => { request = token; return pending.Task; }
        };
        var report = Sample25_InteractiveSales.BuildSummary();
        using var borrowed = await PrepareSalesAsync(report, new Dictionary<string, object?>(), default);
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Source, source).Add(v => v.PreparedReport, borrowed));
        await viewer.Find(".parameter-trigger").ClickAsync(new MouseEventArgs());
        var submission = viewer.Find("form").SubmitAsync();
        viewer.WaitForAssertion(() => Assert.True(request.CanBeCanceled));
        viewer.Render(p => p.Add(v => v.Source, null));
        Assert.True(request.IsCancellationRequested);
        var late = await PrepareSalesAsync(report, new Dictionary<string, object?>(), default);
        pending.SetResult(late);
        await submission;
        Assert.Equal(0, late.PageCount);
        Assert.True(borrowed.PageCount > 0);
        await DisposeComponentsAsync();
        Assert.True(borrowed.PageCount > 0);
    }

    private static Task<PreparedReport> PrepareSalesAsync(Report report, IReadOnlyDictionary<string, object?> values,
        CancellationToken token) => new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            Parameters = values
        }, cancellationToken: token);
}
