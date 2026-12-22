using Reporting.Benchmarks;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Rendering.Skia;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class CommercialDocumentTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavePackage_PartialFinalGroup_PreservesOrdersAndSubtotalsAcrossAuthors(bool rich)
    {
        const int count = 51;
        var report = SalesWorkload.Build(count, rich);
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var designer = new Report(state.BuildDefinition(), report.DataSources);
        using var surface = new SkiaRenderingContext();
        var canvas = SalesWorkload.Record(count, rich, surface);
        var expected = await ReadAsync(canvas, rich);
        Assert.Equal(57, expected.Length);
        Assert.Equal("Store 1", expected[0]);
        Assert.Equal($"Subtotal BRL {553.37m:0.00}", expected[26]);
        Assert.Equal("Store 3", expected[^3]);
        Assert.StartsWith("Order 51 | SKU-0051", expected[^2]);
        Assert.Equal(expected, await ReadAsync(await report.PaginateAsync(), rich));
        Assert.Equal(expected, await ReadAsync(await designer.PaginateAsync(), rich));
    }

    private static async Task<string[]> ReadAsync(RenderedReport report, bool rich)
    {
        using var file = new MemoryStream();
        RenderedReportFile.SavePackage(report, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file, new() { MaxMaterializedBytes = 1 });
        Assert.Equal(3, package.PageCount);
        using var pages = package.OpenPages();
        var result = new List<string>();
        foreach (var page in pages)
        {
            var lines = page.Primitives.OfType<DrawTextPrimitive>().ToArray();
            Assert.Equal($"Store {page.PageNumber}", lines[0].Text);
            Assert.StartsWith("Subtotal BRL ", lines[^1].Text);
            foreach (var line in lines[1..^1])
            {
                Assert.Equal(rich, line.Lines.Count > 0 && line.Lines[0].Fragments.Count > 1);
            }
            result.AddRange(lines.Select(line => line.Text));
        }
        var exporter = new SkiaPdfExporter(new() { CreationDate = DateTime.UnixEpoch });
        using var pdf = new MemoryStream();
        await exporter.ExportAsync(package, pdf);
        Assert.Equal(exporter.ExportToBytes(report), pdf.ToArray());
        return result.ToArray();
    }
}
