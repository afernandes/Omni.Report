using System.Xml.Linq;
using Reporting.CodeFirst;
using Reporting.Layout.Primitives;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Fonts;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Analysis;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ReportFontTests
{
    [Fact]
    public void Analyze_MissingInlineFont_ReportsTheExactRun()
    {
        using var scope = ReportFonts.Use(Builder().Build());
        var report = ReportBuilder.Create("Fonts")
            .Detail(d => d.Height(12).Text(t => t.Literal("First ").Literal("Second", r => r.Font("Missing-Report-Font-80341", 14)))
                .At(0, 0).Size(100, 12)).Build();
        var issues = new ReportAnalyzer().Analyze(report.Definition);
        Assert.Contains(issues, i => i.Code == "FONT001" && i.Property == "Paragraphs[0].Runs[1].Style.Font");
    }

    private const string Resource = "FontTests.codicon.ttf";

    private static ReportFontBuilder Builder(bool web = false) =>
        new ReportFontBuilder().AddResource(typeof(ReportFontTests).Assembly, Resource, web);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Export_RecordedPrivateFont_RespectsWebDistribution(bool web)
    {
        var resolver = Builder(web).Build();
        using var scope = ReportFonts.Use(resolver);
        var face = Assert.Single(resolver.Faces);
        var style = new TextStyle(new Font(face.Family, 14), Color.Black);
        using var renderer = new SkiaRenderingContext();
        using var context = new RecordingRenderingContext(renderer);
        const string glyph = "\uea60";
        var measured = context.MeasureText(glyph, style);
        Assert.True(measured.Width.Mils > 0);
        context.BeginPage(PageSetup.A4Portrait);
        context.DrawText(glyph, new Rectangle(Unit.FromMm(1), Unit.FromMm(1), Unit.FromMm(50), Unit.FromMm(20)), style);
        context.EndPage();
        var report = context.ToRenderedReport();
        var svg = new SvgExporter().RenderPage(report.Pages[0]).SvgMarkup;
        var document = XDocument.Parse(svg);
        Assert.Contains(glyph, document.Root!.Value);
        Assert.Equal(web, svg.Contains("data:font/ttf;base64,", StringComparison.Ordinal));
        using var pdf = new MemoryStream();
        new SkiaPdfExporter().Export(report, pdf);
        using var parsed = UglyToad.PdfPig.PdfDocument.Open(pdf.ToArray());
        Assert.Single(parsed.GetPage(1).Letters);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Prepare_CodeFirstPrivateFont_ReopensWithSameFamilyAndPageBreaks(bool json)
    {
        var resolver = Builder().Build();
        using var scope = ReportFonts.Use(resolver);
        var family = resolver.Faces[0].Family;
        const string glyph = "\uea60";
        var report = ReportBuilder.Create("Fonts")
            .DataSource("Rows", new[] { new { Id = 1 }, new { Id = 2 } })
            .DetailDataSet("Rows")
            .Detail(d => d.Height(160).Label(glyph).At(1, 1).Size(45, 9).Font(family, 14))
            .Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var reopened = new DesignerState();
        if (json) reopened.LoadRepJson(state.SaveRepJson());
        else reopened.Load(state.Save());

        foreach (var definition in new[] { report.Definition, reopened.BuildDefinition() })
        {
            using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
            {
                Definition = definition,
                DataSources = report.DataSources
            });
            Assert.Equal(2, prepared.PageCount);
            for (var index = 0; index < 2; index++)
            {
                var label = Assert.Single(prepared.GetPage(index).Primitives.OfType<DrawTextPrimitive>());
                Assert.Equal(glyph, label.Text);
                Assert.Equal(family, label.Style.Font.Family);
                Assert.Equal(14, label.Style.Font.Size);
            }
        }
    }

    [Fact]
    public void DrawText_RegisteredGlyph_MeasuresOneEmAndPaintsInk()
    {
        var resolver = Builder().Build();
        using var scope = ReportFonts.Use(resolver);
        using var renderer = new SkiaRenderingContext();
        var style = new TextStyle(new Font(resolver.Faces[0].Family, 14), Color.Black);
        const string glyph = "\uea60";
        Assert.InRange(renderer.MeasureText(glyph, style).Width.ToMm(), 4.6, 5.3);
        renderer.BeginPage(PageSetup.A4Portrait);
        renderer.DrawText(glyph, new Rectangle(Unit.FromMm(1), Unit.FromMm(1), Unit.FromMm(50), Unit.FromMm(20)), style);
        renderer.EndPage();
        using var bitmap = SkiaSharp.SKBitmap.Decode(renderer.GetPagePng(0));
        Assert.Contains(bitmap.Pixels, pixel => pixel.Alpha > 128 && pixel.Red < 128);
    }

    [Fact]
    public void Resolve_ScopedFallbackAndStrictMode_RestoreOuterResolver()
    {
        var outer = ReportFonts.Current;
        var family = Builder().Build().Faces[0].Family;
        var resolver = Builder().UseFallback(family).Build();
        var missing = new Font("Missing-Report-Font-80341", 12);
        using (ReportFonts.Use(resolver))
        {
            Assert.True(ReportFonts.ResolveForRendering(missing)!.FamilyMissing);
            Assert.Equal(family, ReportFonts.ResolveForRendering(missing)!.Family);
            using (ReportFonts.Use(Builder().UseStrictMode().Build()))
            {
                using var renderer = new SkiaRenderingContext();
                Assert.Throws<InvalidOperationException>(() => renderer.MeasureText("a", new TextStyle(missing, Color.Black)));
                Assert.Throws<InvalidOperationException>(() => ReportFonts.ResolveForRendering(new Font(family, 12, FontStyle.Bold)));
                Assert.False(ReportFonts.ResolveForRendering(new Font(family, 12, FontStyle.Underline))!.Substituted);
            }
            Assert.Same(resolver, ReportFonts.Current);
        }
        Assert.Same(outer, ReportFonts.Current);
    }

    [Fact]
    public void AddStream_InvalidOrDuplicateFont_RejectsInputAndLeavesStreamOpen()
    {
        using var invalid = new MemoryStream([1, 2, 3]);
        Assert.Throws<InvalidDataException>(() => new ReportFontBuilder().AddStream(invalid));
        using var stream = typeof(ReportFontTests).Assembly.GetManifestResourceStream(Resource)!;
        Assert.Throws<InvalidOperationException>(() => Builder().AddStream(stream));
        Assert.True(stream.CanRead);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Analyze_MissingFamilyAndVariant_ReportsComponentAndSeverity(bool strict)
    {
        var resolver = Builder().UseStrictMode(strict).Build();
        using var scope = ReportFonts.Use(resolver);
        var state = new DesignerState();
        state.ReplaceActiveReport(new ReportDefinitionViewModel("Test"));
        var band = state.Report.FindBand(DesignerBandKind.Detail)!;
        var label = new ElementViewModel(DesignerElementKind.Label, "label1") { FontFamily = "Missing-Report-Font-80341" };
        band.AddElement(label);
        var analyzer = new ReportAnalyzer();
        var issue = Assert.Single(analyzer.Analyze(state.BuildDefinition()), i => i.Code == "FONT001");
        Assert.Equal(label.Id, issue.ElementId);
        Assert.Equal(strict ? IssueSeverity.Error : IssueSeverity.Warning, issue.Severity);
        label.FontFamily = resolver.Faces[0].Family;
        label.IsBold = true;
        Assert.Contains(analyzer.Analyze(state.BuildDefinition()), i => i.Code == "FONT002");
    }
}
