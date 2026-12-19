using Bunit;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Output;
using Reporting.Output.Excel;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task ExportExcel_WithoutHostProjection_OffersLayoutOnlyAndValidatesRange()
    {
        Services.AddSingleton<IReportExporter>(new ExcelExporter());
        var report = await Sample24_PaginatedSalesMatrix.Build(true).PaginateAsync();
        ReportExportEventArgs? result = null;
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, report)
            .Add(v => v.OnExported, args => { result = args; }));
        viewer.Find("button[title='Export XLSX']").Click();
        Assert.Empty(viewer.FindAll(".excel-data"));
        viewer.Find(".excel-pages").Change("range");
        viewer.Find(".excel-range").Input("4-2");
        Assert.True(viewer.Find(".excel-submit").HasAttribute("disabled"));
        viewer.Find(".excel-range").Input("2-4");
        viewer.Find(".excel-split").Change(true);
        viewer.Find(".excel-freeze").Change(false);
        await viewer.Find(".excel-submit").ClickAsync(new MouseEventArgs());
        Assert.NotNull(result);
        using var workbook = new XLWorkbook(new MemoryStream(result.Bytes));
        Assert.Equal(new[] { "Page 2", "Page 3", "Page 4" }, workbook.Worksheets.Select(s => s.Name));
        Assert.All(workbook.Worksheets, s => Assert.Equal(0, s.SheetView.SplitRow));
    }

    [Fact]
    public async Task ExportExcel_ConfirmedAnalysis_RechecksAccessAndGroupsAuthorizedRows()
    {
        var exporter = new ExcelExporter();
        Services.AddSingleton<IReportExporter>(exporter);
        var report = Sample01_VendasPorCliente.Build();
        var rendered = await report.PaginateAsync();
        int grants = 0;
        var analysis = new ExcelAnalysis(report.Definition, report.StreamAnalysis((_, _) => { grants++; return true; }));
        ReportExportEventArgs? result = null;
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, rendered)
            .Add(v => v.ExcelAnalysis, analysis).Add(v => v.OnExported, args => { result = args; }));
        viewer.Find("button[title='Export XLSX']").Click();
        viewer.Find(".excel-data").Click();
        Assert.Empty(viewer.FindAll(".excel-pages"));
        viewer.Find(".excel-dialog [data-dismiss]").Click();
        Assert.Equal(0, grants);
        Assert.Null(result);
        viewer.Find("button[title='Export XLSX']").Click();
        viewer.Find(".excel-data").Click();
        viewer.Find(".excel-group").Change("0");
        viewer.Find(".excel-check input").Change(false);
        await viewer.Find(".excel-submit").ClickAsync(new MouseEventArgs());
        Assert.Equal(5, grants);
        Assert.NotNull(result);
        using var workbook = new XLWorkbook(new MemoryStream(result.Bytes));
        Assert.Equal(4, workbook.Worksheets.Count);
        Assert.All(workbook.Worksheets, s => Assert.False(s.AutoFilter.IsEnabled));
        Assert.True(exporter.Defaults.AutoFilter);
        Assert.Null(report.Definition.Analysis!.GroupColumn);
    }

    [Fact]
    public async Task ExportExcel_RevokedAccess_DoesNotDownloadOrFallBackToLayout()
    {
        Services.AddSingleton<IReportExporter>(new ExcelExporter());
        var report = Sample01_VendasPorCliente.Build();
        var rendered = await report.PaginateAsync();
        var analysis = new ExcelAnalysis(report.Definition, report.StreamAnalysis((_, _) => false));
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, rendered).Add(v => v.ExcelAnalysis, analysis));
        viewer.Find("button[title='Export XLSX']").Click();
        viewer.Find(".excel-data").Click();
        await viewer.Find(".excel-submit").ClickAsync(new MouseEventArgs());
        Assert.DoesNotContain(JSInterop.Invocations, i => i.Identifier == "omniViewer.download");
        Assert.Contains("Could not complete", viewer.Markup);
    }
}
