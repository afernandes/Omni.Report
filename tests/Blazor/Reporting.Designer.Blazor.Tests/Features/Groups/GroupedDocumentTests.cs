using Reporting.CodeFirst;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Tests;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class GroupedDocumentTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3997)]
    public async Task SavePackage_GroupedLabels_PreservesModulesAcrossAllAuthoringPaths(int firstId)
    {
        var definition = Sample36D_GroupedLabels.Build(firstId);
        var state = new DesignerState();
        state.LoadDefinition(definition.Definition);
        var designer = new Report(state.BuildDefinition(), definition.DataSources);
        using var metrics = new SkiaRenderingContext();
        var code = await ReplayAsync(await definition.PaginateAsync());
        Assert.True(code.Length > 800);
        Assert.Equal(code, await ReplayAsync(await designer.PaginateAsync()));
        using var recorder = new RecordingRenderingContext(metrics);
        Sample36D_GroupedLabels.Draw(recorder, firstId);
        Assert.Equal(code, await ReplayAsync(recorder.ToRenderedReport()));
    }

    private static async Task<Rectangle[]> ReplayAsync(RenderedReport document)
    {
        using var file = new MemoryStream();
        RenderedReportFile.Save(document, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file);
        var original = Assert.Single(document.Pages);
        var restored = package.GetPage(0);
        var svg = new SvgExporter();
        Assert.Equal(SvgComparison.Normalize(svg.RenderPage(original).SvgMarkup),
            SvgComparison.Normalize(svg.RenderPage(restored).SvgMarkup));
        var exporter = new SkiaPdfExporter(new() { CreationDate = DateTime.UnixEpoch });
        using var pdf = new MemoryStream();
        await exporter.ExportAsync(package, pdf);
        Assert.Equal(exporter.ExportToBytes(document), pdf.ToArray());
        Assert.True(package.ExpandedBytes < 100_000);
        Assert.Equal(original.Primitives.OfType<DrawRectanglePrimitive>(),
            restored.Primitives.OfType<DrawRectanglePrimitive>());
        Assert.Equal(original.Primitives.Select(p => p.GetType()), restored.Primitives.Select(p => p.GetType()));
        return restored.Primitives.OfType<DrawRectanglePrimitive>()
            .Where(p => p.Fill is not null).Select(p => p.Bounds).ToArray();
    }
}
