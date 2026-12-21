using ClosedXML.Excel;
using Reporting.CodeFirst;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class RotatedLabelTests
{
    [Fact]
    public async Task Export_GroupedLabels_PreservesShelfNamesAndReportsRotationFallback()
    {
        var report = await Sample36D_GroupedLabels.Build().PaginateAsync();
        var warnings = new List<ExportWarning>();
        using var output = new MemoryStream();
        new ExcelExporter(new ExcelExportOptions { OnWarning = warnings.Add }).Export(report, output);
        Assert.Contains(warnings, w => w.Code == ExportWarning.TextRotationNotRepresentable);
        output.Position = 0;
        using var workbook = new XLWorkbook(output);
        var shelves = workbook.Worksheet(1).CellsUsed()
            .Where(cell => cell.GetString().StartsWith("Shelf-", StringComparison.Ordinal))
            .ToDictionary(cell => cell.GetString(), cell => cell.Style.Alignment.TextRotation);
        Assert.Equal(4, shelves.Count);
        Assert.Equal(0, shelves["Shelf-0"]);
        Assert.Equal(-90, shelves["Shelf-1"]);
        Assert.Equal(0, shelves["Shelf-2"]);
        Assert.Equal(90, shelves["Shelf-3"]);
    }

    [Fact]
    public async Task Export_FreeAngles_ReportsOnlyUnrepresentableCellsWithoutRounding()
    {
        var report = await ReportBuilder.Create("Angles").Detail(b => b.Height(40)
            .Label("Clockwise").Bounds(0, 0, 30, 40).Angle(35)
            .Label("Reverse").Bounds(35, 0, 30, 40).Angle(315)
            .Label("Fraction").Bounds(70, 0, 30, 40).Angle(35.5)
            .Label("Obtuse").Bounds(105, 0, 30, 40).Angle(135)).Build().PaginateAsync();
        var warnings = new List<ExportWarning>();
        using var output = new MemoryStream();
        new ExcelExporter(new ExcelExportOptions { OnWarning = warnings.Add }).Export(report, output);
        var warning = Assert.Single(warnings, w => w.Code == ExportWarning.TextRotationNotRepresentable);
        Assert.Equal(2, warning.Count);
        output.Position = 0;
        using var workbook = new XLWorkbook(output);
        var cells = workbook.Worksheet(1).CellsUsed().ToDictionary(c => c.GetString());
        Assert.Equal(-35, cells["Clockwise"].Style.Alignment.TextRotation);
        Assert.Equal(45, cells["Reverse"].Style.Alignment.TextRotation);
        Assert.Equal(0, cells["Fraction"].Style.Alignment.TextRotation);
        Assert.Equal(0, cells["Obtuse"].Style.Alignment.TextRotation);
    }

    [Fact]
    public async Task Export_RotatedLabels_PreservesVerticalTextAndReportsUpsideDownFallback()
    {
        var report = await Sample36_RotatedLabels.Build(4).PaginateAsync();
        var warnings = new List<ExportWarning>();
        using var output = new MemoryStream();
        new ExcelExporter(new ExcelExportOptions { OnWarning = warnings.Add }).Export(report, output);
        var warning = Assert.Single(warnings, w => w.Code == ExportWarning.TextRotationNotRepresentable);
        Assert.Equal(1, warning.Count);
        output.Position = 0;
        using var workbook = new XLWorkbook(output);
        var cells = workbook.Worksheet(1).CellsUsed().Where(c => c.GetString().StartsWith("SKU-", StringComparison.Ordinal)).ToDictionary(c => c.GetString());
        Assert.Equal(-90, cells["SKU-000002"].Style.Alignment.TextRotation);
        Assert.Equal(90, cells["SKU-000004"].Style.Alignment.TextRotation);
        Assert.Equal(0, cells["SKU-000003"].Style.Alignment.TextRotation);
    }

    [Fact]
    public async Task Export_RotatedRichText_PreservesVerticalTextAndReportsUpsideDownFallback()
    {
        var report = await Sample36_RotatedLabels.BuildRichText().PaginateAsync();
        var warnings = new List<ExportWarning>();
        using var output = new MemoryStream();
        new ExcelExporter(new ExcelExportOptions { OnWarning = warnings.Add }).Export(report, output);
        var warning = Assert.Single(warnings, w => w.Code == ExportWarning.TextRotationNotRepresentable);
        Assert.Equal(1, warning.Count);
        output.Position = 0;
        using var workbook = new XLWorkbook(output);
        var cells = workbook.Worksheet(1).CellsUsed().Where(c => c.GetString().StartsWith("Inventory", StringComparison.Ordinal)).ToArray();
        Assert.Equal(4, cells.Length);
        Assert.All(cells, c => Assert.True(c.HasRichText));
        Assert.Equal(-90, cells[1].Style.Alignment.TextRotation);
        Assert.Equal(90, cells[3].Style.Alignment.TextRotation);
        Assert.Equal(0, cells[2].Style.Alignment.TextRotation);
    }
}
