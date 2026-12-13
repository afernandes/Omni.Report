using Reporting.CodeFirst;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class SemanticColorTests
{
    private static readonly Color Primary = Color.Semantic("Primary", Color.FromHex("#80442211"));

    private static ReportPalette Palette(Color color) =>
        new(new Dictionary<string, Color> { ["primary"] = color });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrepareAsync_ReopenedReportWithConcurrentPalettes_IsolatesColorsAndPreservesDefinition(bool json)
    {
        var report = ReportBuilder.Create("Brands")
            .Detail(d => d.Height(12).Label("Title").At(1, 1).Size(50, 10)
                .Color(Primary).BackgroundGradient(Color.White, Primary, BackgroundGradientType.TopBottom))
            .Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var reopened = new DesignerState();
        if (json) reopened.LoadRepJson(state.SaveRepJson());
        else reopened.Load(state.Save());

        var definition = reopened.BuildDefinition();
        async Task<RenderedPage> Generate(ReportPalette? palette)
        {
            using var scope = palette?.Use();
            await Task.Yield();
            using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
            {
                Definition = definition,
                DataSources = report.DataSources
            });
            return prepared.GetPage(0);
        }

        var pages = await Task.WhenAll(Generate(Palette(Color.Blue)), Generate(Palette(Color.Red)), Generate(null));
        Color[] expected = [Color.Blue, Color.Red, Color.FromHex("#80442211")];
        for (var i = 0; i < pages.Length; i++)
        {
            var items = pages[i].Primitives;
            Assert.Equal(expected[i], Assert.Single(items.OfType<DrawTextPrimitive>()).Style.ForeColor);
            Assert.Contains(items.OfType<DrawRectanglePrimitive>(), p => p.Fill?.GradientEndColor == expected[i]);
        }
        Assert.Null(ReportPalette.Current);
        Assert.Equal(Primary, Assert.Single(reopened.Report.AllElements()).ForeColor);
    }

    [Fact]
    public void EndPage_NestedPalette_RecordsLiteralAndRestoresOuterScope()
    {
        using var renderer = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(renderer);
        using var outer = Palette(Color.Red).Use();
        using (Palette(Color.Blue).Use())
        {
            foreach (var context in new IRenderingContext[] { renderer, recorder })
            {
                context.BeginPage(PageSetup.A4Portrait);
                context.DrawRectangle(new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(30), Unit.FromMm(30)),
                    null, new BrushStyle(Primary));
                context.EndPage();
            }
        }
        Assert.Equal(Color.Red, Primary.Resolve());
        using var bitmap = SkiaSharp.SKBitmap.Decode(renderer.GetPagePng(0));
        Assert.Equal(SkiaSharp.SKColors.Blue, bitmap.GetPixel(20, 20));
        var rectangle = Assert.Single(recorder.Pages[0].Primitives.OfType<DrawRectanglePrimitive>());
        Assert.Equal(Color.Blue, rectangle.Fill?.Color);
    }

    [Fact]
    public void Resolve_PaletteSourceChanges_PreservesSnapshotAndLiteralColors()
    {
        var values = new Dictionary<string, Color> { ["PRIMARY"] = Color.Green };
        var palette = new ReportPalette(values);
        values["PRIMARY"] = Color.White;
        Assert.Equal(Color.Green, Primary.Resolve(palette));
        Assert.Equal(Color.Black, Color.Black.Resolve(palette));
        Assert.Equal(Primary, System.Text.Json.JsonSerializer.Deserialize<Color>(
            System.Text.Json.JsonSerializer.Serialize(Primary)));
    }

    [Fact]
    public void Semantic_InvalidReferences_RejectsCyclesAndMalformedKeys()
    {
        Assert.Throws<ArgumentException>(() => Palette(Primary));
        Assert.Throws<ArgumentException>(() => Color.Semantic("Nested", Primary));
        Assert.Throws<FormatException>(() => Color.FromHex("@bad|name:#FFFFFF"));
        Assert.Equal(Primary, Color.FromHex(Primary.ToDefinition()));
        Assert.NotEqual(Primary, Primary.Resolve(null));
        Assert.Equal(Primary.Resolve(null), Primary.Resolve(new ReportPalette(new Dictionary<string, Color>())));
    }
}
