using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ColorOutputTests
{
    [Fact]
    public void DrawRectangle_TranslucentCanvasFill_CompositesAndExports()
    {
        var color = Color.FromHex("#80FF0000");
        var box = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(40), Unit.FromMm(40));
        using var renderer = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(renderer);
        foreach (var target in new IRenderingContext[] { renderer, recorder })
        {
            target.BeginPage(PageSetup.A4Portrait);
            target.DrawRectangle(box, null, BrushStyle.White);
            target.DrawRectangle(box, null, new BrushStyle(color));
            target.EndPage();
        }
        using var bitmap = SkiaSharp.SKBitmap.Decode(renderer.GetPagePng(0));
        var pixel = bitmap.GetPixel(20, 20);
        Assert.Equal(255, pixel.Red);
        Assert.InRange((int)pixel.Green, 126, 128);
        Assert.Equal(pixel.Green, pixel.Blue);
        var report = recorder.ToRenderedReport();
        var svg = new SvgExporter().RenderPage(report.Pages[0]).SvgMarkup;
        Assert.Contains("opacity", svg);
        using var pdf = new MemoryStream();
        new SkiaPdfExporter().Export(report, pdf);
        Assert.Contains("/ca ", System.Text.Encoding.Latin1.GetString(pdf.ToArray()));
    }

    [Fact]
    public void LoadDefinition_CodeFirstGradient_CollectsBothStopsAndReopensWithoutEvaluatingExpressions()
    {
        var start = Color.FromHex("#01234567");
        var end = Color.FromHex("#FEDCBA98");
        var report = ReportBuilder.Create("Fill")
            .Detail(d => d.Height(12).Label("Total").At(1, 1).Size(50, 10)
                .BackgroundGradient(start, end, BackgroundGradientType.DiagonalRight))
            .Build();
        var state = new DesignerState { RdlAdapter = new Reporting.Serialization.RdlAdapter() };
        state.LoadDefinition(report.Definition);
        var colors = ReportColorCollector.Collect(state.Report);
        Assert.Contains(start, colors);
        Assert.Contains(end, colors);
        var reopened = new DesignerState { RdlAdapter = new Reporting.Serialization.RdlAdapter() };
        reopened.Load(state.Save());
        var item = Assert.Single(reopened.Report.AllElements());
        Assert.Equal(start, item.BackgroundColor);
        Assert.Equal(end, item.BackgroundGradientEndColor);
        Assert.Equal(BackgroundGradientType.DiagonalRight, item.BackgroundGradient);
    }

    [Fact]
    public void DesignColors_NamedStyleUpdates_RefreshesInheritedColorsWithoutOverwritingLiterals()
    {
        var report = new ReportDefinitionViewModel("Colors");
        report.SetNamedStyle("Heading", new Style(ForeColor: Color.Blue, BackgroundColor: Color.White));
        var item = new ElementViewModel(DesignerElementKind.Label, "a") { BasedOn = "Heading", ForeColor = Color.Red };
        Assert.Equal(Color.White, report.DesignColors(item).BackgroundColor);
        report.SetNamedStyle("Heading", new Style(ForeColor: Color.Green, BackgroundColor: Color.Black));
        Assert.Equal(Color.Black, report.DesignColors(item).BackgroundColor);
        Assert.Equal(Color.Red, report.DesignColors(item).ForeColor);
    }

    [Theory]
    [InlineData(BackgroundGradientType.Angled, 90, 65, 190)]
    [InlineData(BackgroundGradientType.Split, 90, 0, 255)]
    [InlineData(BackgroundGradientType.Reflected, 90, 130, 130)]
    public void DrawRectangle_VerticalGradient_PreservesStopsInCanvasSvgAndPdf(
        BackgroundGradientType type, int angle, int first, int last)
    {
        using var renderer = new SkiaRenderingContext(100);
        using var recorder = new RecordingRenderingContext(renderer);
        foreach (var target in new IRenderingContext[] { renderer, recorder })
        {
            target.BeginPage(PageSetup.A4Portrait);
            var bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(50.8), Unit.FromMm(25.4));
            target.DrawRectangle(bounds, null, new BrushStyle(Color.Black, Color.White, type, angle));
            target.EndPage();
        }
        using var bitmap = SkiaSharp.SKBitmap.Decode(renderer.GetPagePng(0));
        Assert.InRange((int)bitmap.GetPixel(50, 25).Red, first - 8, first + 8);
        Assert.InRange((int)bitmap.GetPixel(50, 75).Red, last - 8, last + 8);
        var report = recorder.ToRenderedReport();
        var svg = new SvgExporter().RenderPage(report.Pages[0]).SvgMarkup;
        Assert.Contains("linearGradient", svg);
        Assert.Equal(type switch
        {
            BackgroundGradientType.Reflected => 3,
            BackgroundGradientType.Split => 4,
            _ => 2
        }, svg.Split("<stop").Length - 1);
        using var pdf = new MemoryStream();
        new SkiaPdfExporter().Export(report, pdf);
        Assert.Contains("/Shading", System.Text.Encoding.Latin1.GetString(pdf.ToArray()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrepareAsync_AngledCodeFirstFill_PreservesAngleAfterDesignerRoundTrip(bool json)
    {
        var report = ReportBuilder.Create("Angle")
            .Detail(d => d.Height(12).Label("Title").At(1, 1).Size(50, 10)
                .BackgroundGradient(Color.Blue, Color.Red, BackgroundGradientType.Angled, 37))
            .Build();
        var state = new DesignerState { RdlAdapter = new Reporting.Serialization.RdlAdapter() };
        state.LoadDefinition(report.Definition);
        var reopened = new DesignerState { RdlAdapter = new Reporting.Serialization.RdlAdapter() };
        if (json) reopened.LoadRepJson(state.SaveRepJson());
        else reopened.Load(state.Save());
        Assert.Equal(37, Assert.Single(reopened.Report.AllElements()).BackgroundGradientAngle);
        using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = reopened.BuildDefinition(),
            DataSources = report.DataSources
        });
        var fill = Assert.Single(prepared.GetPage(0).Primitives.OfType<DrawRectanglePrimitive>()).Fill!;
        Assert.Equal(37, fill.GradientAngle);
        var axis = GradientAxis.Create(fill, 0, 0, 200, 100);
        Assert.Equal(37, Math.Atan2(axis.Y2 - axis.Y1, axis.X2 - axis.X1) * 180 / Math.PI, 3);
        var rdl = reopened.SaveRdl(false, out var warnings);
        Assert.Contains(warnings, w => w.Contains("RDL_GRADIENT", StringComparison.Ordinal));
        Assert.DoesNotContain(">Angled<", System.Text.Encoding.UTF8.GetString(rdl));
    }
}
