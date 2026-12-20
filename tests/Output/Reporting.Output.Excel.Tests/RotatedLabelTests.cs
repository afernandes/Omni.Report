using ClosedXML.Excel;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class RotatedLabelTests
{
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
}
