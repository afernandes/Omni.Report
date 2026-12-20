using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Docx.Tests;

public sealed class RotatedLabelTests
{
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
}
