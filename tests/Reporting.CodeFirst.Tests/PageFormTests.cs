using System.IO.Compression;
using System.Text.Json;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using SkiaSharp;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class PageFormTests
{
    [Fact]
    public async Task PaginateAsync_PageBindings_MatchesCanvasWithoutPersistingFormulas()
    {
        var form = new PageForm(Image(SKColors.Red))
        {
            Area = PageFormArea.Manual,
            Destinations = PageFormDestination.Digital,
            Width = 20.Mm(),
            Height = 10.Mm(),
            Expressions = new PageFormExpressions
            {
                Visible = "Page.Number = Page.Total",
                X = "Parameters.Offset",
                Width = "Page.Number * 20",
                PreserveAspectRatio = "Page.Number = 1"
            }
        };
        var report = ReportBuilder.Create("Invoices")
            .Parameters(p => p.Add("Offset", defaultValue: 7))
            .Page(p => p.A4().Landscape().Form(form))
            .DataSource("Items", new[] { new { Id = 1 }, new { Id = 2 } })
            .DetailDataSet("Items")
            .Detail(d => d.Height(110).Label("Invoice").At(0, 0).Size(40, 8))
            .Build();
        var prepared = await report.PaginateAsync();
        var reopened = RoundTrip(prepared, 5, 1);
        Assert.Equal(2, reopened.Pages.Count);
        Assert.Null(reopened.Pages[0].PageSetup.Form);
        var actual = reopened.Pages[1].PageSetup.Form!;
        Assert.Null(actual.Expressions);
        Assert.Equal(7.Mm(), actual.X);
        Assert.Equal(40.Mm(), actual.Width);
        Assert.False(actual.PreserveAspectRatio);
        var sheet = PhysicalPageSetup.A4Portrait with { Form = form };
        var resolved = sheet.ResolveForm(expression => expression switch
        {
            "Page.Number = Page.Total" => true,
            "Parameters.Offset" => 7,
            "Page.Number * 20" => 40,
            _ => false
        });
        Assert.Equal(actual, resolved.Form);
        var guide = sheet with { Form = form with { Destinations = PageFormDestination.DesignOnly } };
        Assert.Null(guide.ResolveForm(_ => throw new InvalidOperationException()).Form);
        Assert.Throws<InvalidOperationException>(() => sheet.ResolveForm(_ => "invalid"));
    }

    [Fact]
    public async Task PlayPage_ReopenedLandscapeReport_SwitchesPaperWithoutReplacingWatermarks()
    {
        var form = new PageForm(new(Image(SKColors.Red))) { Destinations = PageFormDestination.Digital, PreserveAspectRatio = false };
        var mark = new PageWatermark
        {
            Text = new WatermarkText("DRAFT"),
            Image = new WatermarkImage(new(Image(SKColors.Blue))) { Mode = WatermarkImageMode.Normal, Opacity = 1 }
        };
        var report = ReportBuilder.Create("Invoices")
            .Page(p => p.A4().Landscape().Margins(11, 12, 13, 14).Form(form))
            .Watermarks(marks => marks
                .Add(new NamedWatermark("Notice", mark) { TextExpression = "'CONFIDENTIAL'" })
                .Apply("Notice", WatermarkPages.All))
            .DataSource("Items", new[] { new { Code = "590123412345" }, new { Code = "590123412346" } })
            .DetailDataSet("Items")
            .Detail(d =>
            {
                d.Height(110).Label("Invoice").At(0, 0).Size(40, 8);
                d.Barcode("Fields.Code", BarcodeSymbology.Ean13).Bounds(0, 12, 50, 20);
            })
            .Build();

        var prepared = await report.PaginateAsync();
        Assert.Equal(2, prepared.Pages.Count);
        var loaded = RoundTrip(prepared, 5, 2);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(prepared, stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        using var pages = package.OpenPages([1, 0, 1]);
        Assert.Equal(new[] { 2, 1, 2 }, pages.Select(p => p.PageNumber));
        var colors = await Task.WhenAll(
            Task.Run(() => Sample(loaded.Pages[0], PageFormDestination.Print)),
            Task.Run(() => Sample(loaded.Pages[0], PageFormDestination.Export)));
        Assert.Equal(new[] { SKColors.White, SKColors.Red }, colors);
        foreach (var index in new[] { 1, 0 })
        {
            var page = loaded.Pages[index];
            Assert.Equal(form, page.PageSetup.Form);
            Assert.Equal(mark.Image, page.PageSetup.Watermark?.Image);
            Assert.Equal("CONFIDENTIAL", page.PageSetup.Watermark?.Text?.Value);
            Assert.Equal(297, page.PageSetup.PageWidth.ToMm(), 1);
            var content = (form with { Area = PageFormArea.Content }).GetBounds(page.PageSetup);
            Assert.Equal(14.Mm(), content.X);
            Assert.Equal(11.Mm(), content.Y);
            Assert.Contains(page.Primitives.OfType<DrawTextPrimitive>(), t => t.Text == "Invoice");
            Assert.Contains(page.Primitives, p => p is DrawRectanglePrimitive);
            Assert.Equal(SKColors.Blue, Sample(page, PageFormDestination.Export, x: 5, y: 5));
            Assert.Equal(SKColors.Blue, Sample(page, PageFormDestination.Print, x: 5, y: 5));
            Assert.Equal(SKColors.White, Sample(page, PageFormDestination.Print));
            Assert.Equal(SKColors.Red, Sample(page, PageFormDestination.Export));
            Assert.Equal(SKColors.Red, Sample(page, PageFormDestination.Print, PaperMode.PlainPaper));
            Assert.Equal(SKColors.White, Sample(page, PageFormDestination.Print, PaperMode.PreprintedPaper));
            Assert.Equal(SKColors.Red, Sample(page, PageFormDestination.Preview));
            Assert.Equal(form, page.PageSetup.Form);
        }
    }

    [Fact]
    public async Task Save_DesignOnlyForm_LeavesNoGuideInRecordedOrManuallyConstructedPages()
    {
        var form = new PageForm(new(Image(SKColors.Red)));
        var report = ReportBuilder.Create("Guide").Page(p => p.Form(form))
            .Detail(d => d.Height(10).Label("Order").At(0, 0).Size(30, 6)).Build();
        Assert.Null(Assert.Single((await report.PaginateAsync()).Pages).PageSetup.Form);
        var setup = PhysicalPageSetup.A4Portrait with { Form = form };
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(setup, page => page.Text("Order", text => text.Size(30, 6)));
        var recorded = Assert.Single(recorder.ToRenderedReport().Pages);
        Assert.Null(recorded.PageSetup.Form);
        var manual = recorded with { PageSetup = setup };
        var restored = RoundTrip(new RenderedReport("Guide", new([manual])), 4, 0);
        Assert.Null(Assert.Single(restored.Pages).PageSetup.Form);
        Assert.False(form.Includes(PageFormDestination.Print, PaperMode.PlainPaper));
    }

    [Fact]
    public void DrawPage_ManualForm_ClipsToPhysicalBoxAndHonorsPolicy()
    {
        var form = new PageForm(new(Image(SKColors.Red)))
        {
            Area = PageFormArea.Manual,
            X = 10.Mm(),
            Y = 10.Mm(),
            Width = 20.Mm(),
            Height = 20.Mm(),
            Destinations = PageFormDestination.All
        };
        var setup = PhysicalPageSetup.A4Portrait with { Form = form };
        Assert.Equal(form, PageSetup.FromPhysical(setup).Form);
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(setup, _ => { });
        var page = Assert.Single(RoundTrip(recorder.ToRenderedReport(), 5, 1).Pages);
        Assert.Equal(SKColors.White, Sample(page, PageFormDestination.Print, x: 99));
        Assert.Equal(SKColors.Red, Sample(page, PageFormDestination.Print, x: 101));
        Assert.Equal(SKColors.White, Sample(page, PageFormDestination.Print, x: 301));
        Assert.False(form.Includes(PageFormDestination.Print, PaperMode.PlainPaper, allowed: false));
        Assert.Throws<InvalidDataException>(() => (form with { X = 200.Mm() }).Validate(setup));
        Assert.Throws<InvalidDataException>(() => (form with { Width = default }).Validate(setup));
        Assert.Throws<InvalidDataException>(() => (form with { Data = default }).Validate(setup));
        Assert.Throws<ArgumentOutOfRangeException>(() => form.Includes(PageFormDestination.All));
    }

    [Fact]
    public void Load_MislabeledFormPackage_RejectsVersionFour()
    {
        var form = new PageForm(new(Image(SKColors.Red, SKEncodedImageFormat.Jpeg)))
        {
            Destinations = PageFormDestination.All,
            PreserveAspectRatio = false
        };
        var page = new RenderedPage(1, PhysicalPageSetup.A4Portrait with { Form = form }, default);
        var report = new RenderedReport("Sheet", new([page]));
        var restored = Assert.Single(RoundTrip(report, 5, 1).Pages);
        Assert.Equal(form, restored.PageSetup.Form);
        Assert.True(Sample(restored, PageFormDestination.Print).Green < 20);

        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            using var entry = archive.GetEntry("manifest.json")!.Open();
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(entry)!;
            manifest["version"] = 4;
            entry.SetLength(0);
            entry.Position = 0;
            JsonSerializer.Serialize(entry, manifest);
        }
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.Load(stream));
    }

    private static byte[] Image(SKColor color, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(8, 8);
        bitmap.Erase(color);
        using var encoded = bitmap.Encode(format, 100);
        return encoded.ToArray();
    }

    private static SKColor Sample(RenderedPage page, PageFormDestination destination,
        PaperMode paper = PaperMode.UseDocumentSettings, int x = 40, int y = 150)
    {
        using var bitmap = new SKBitmap(320, 200);
        bitmap.Erase(SKColors.White);
        using var canvas = new SKCanvas(bitmap);
        using var context = new SkiaCanvasRenderingContext(canvas, 254) { FormDestination = destination, PaperMode = paper };
        RenderedReportPlayer.PlayPage(page, context);
        return bitmap.GetPixel(x, y);
    }

    private static RenderedReport RoundTrip(RenderedReport report, int version, int resources)
    {
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            using var entry = archive.GetEntry("manifest.json")!.Open();
            using var json = JsonDocument.Parse(entry);
            Assert.Equal(version, json.RootElement.GetProperty("version").GetInt32());
            Assert.Equal(resources, archive.Entries.Count(e => e.FullName.StartsWith("wm/", StringComparison.Ordinal)));
            if (resources == 0)
            {
                using var reader = new StreamReader(archive.GetEntry("pages/000000.json")!.Open());
                Assert.DoesNotContain("\"form\"", reader.ReadToEnd());
            }
        }
        stream.Position = 0;
        return RenderedReportFile.Load(stream);
    }
}
