using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Reporting.CodeFirst;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Docx.Tests;

public sealed class RotatedLabelTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Export_SameLogoAtFourAngles_PreservesAllDrawingRotations(bool nested)
    {
        var report = await (nested ? Sample36D_GroupedLabels.Build() : Sample36_RotatedLabels.BuildSymbols()).PaginateAsync();
        using var output = new MemoryStream();
        new DocxExporter().Export(report, output);
        output.Position = 0;
        using var document = WordprocessingDocument.Open(output, false);
        var rotations = document.MainDocumentPart!.Document!.Descendants<DocumentFormat.OpenXml.Drawing.Transform2D>()
            .Select(t => t.Rotation?.Value ?? 0).Take(4).ToArray();
        Assert.Equal([0, 5400000, 10800000, 16200000], rotations);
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
        new DocxExporter(new DocxExportOptions { OnWarning = warnings.Add }).Export(report, output);
        var warning = Assert.Single(warnings, w => w.Code == ExportWarning.TextRotationNotRepresentable);
        Assert.Equal(4, warning.Count);
        output.Position = 0;
        using var document = WordprocessingDocument.Open(output, false);
        Assert.Empty(document.MainDocumentPart!.Document!.Descendants<TextDirection>());
    }

    [Fact]
    public async Task Export_RotatedLabels_PreservesVerticalTextAndReportsUpsideDownFallback()
    {
        var report = await Sample36_RotatedLabels.Build(4).PaginateAsync();
        var warnings = new List<ExportWarning>();
        using var output = new MemoryStream();
        new DocxExporter(new DocxExportOptions { OnWarning = warnings.Add }).Export(report, output);
        var warning = Assert.Single(warnings, w => w.Code == ExportWarning.TextRotationNotRepresentable);
        Assert.Equal(1, warning.Count);
        output.Position = 0;
        using var document = WordprocessingDocument.Open(output, false);
        var cells = document.MainDocumentPart!.Document!.Descendants<TableCell>()
            .Where(c => c.InnerText.StartsWith("SKU-", StringComparison.Ordinal))
            .ToDictionary(c => c.InnerText);
        Assert.Equal(TextDirectionValues.TopToBottomRightToLeft,
            cells["SKU-000002"].Descendants<TextDirection>().Single().Val!.Value);
        Assert.Equal(TextDirectionValues.BottomToTopLeftToRight,
            cells["SKU-000004"].Descendants<TextDirection>().Single().Val!.Value);
        Assert.Empty(cells["SKU-000003"].Descendants<TextDirection>());
    }

    [Fact]
    public async Task Export_RotatedRichText_PreservesVerticalTextAndReportsUpsideDownFallback()
    {
        var report = await Sample36_RotatedLabels.BuildRichText().PaginateAsync();
        var warnings = new List<ExportWarning>();
        using var output = new MemoryStream();
        new DocxExporter(new DocxExportOptions { OnWarning = warnings.Add }).Export(report, output);
        var warning = Assert.Single(warnings, w => w.Code == ExportWarning.TextRotationNotRepresentable);
        Assert.Equal(1, warning.Count);
        output.Position = 0;
        using var document = WordprocessingDocument.Open(output, false);
        var cells = document.MainDocumentPart!.Document!.Descendants<TableCell>()
            .Where(c => c.InnerText.StartsWith("Inventory", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(4, cells.Length);
        Assert.All(cells, c => Assert.NotEmpty(c.Descendants<Bold>()));
        Assert.Equal(TextDirectionValues.TopToBottomRightToLeft,
            cells[1].Descendants<TextDirection>().Single().Val!.Value);
        Assert.Equal(TextDirectionValues.BottomToTopLeftToRight,
            cells[3].Descendants<TextDirection>().Single().Val!.Value);
        Assert.Empty(cells[2].Descendants<TextDirection>());
    }
}
