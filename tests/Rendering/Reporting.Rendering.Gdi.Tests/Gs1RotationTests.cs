using Reporting.Barcode.Gs1;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

public sealed class Gs1RotationTests
{
    private const string Label = "(01)09520123456788(10)ABC1(21)12345";

    [Fact]
    public void Gs1_InvalidPrintDimensions_LeavesCanvasEmpty()
    {
        using var metrics = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(metrics);
        var data = Gs1Validator.Parse(Label, Gs1Target.Code128);
        recorder.DrawPage(Paper.PageSetup.A4Portrait, page =>
        {
            var error = Assert.Throws<InvalidDataException>(() => page.Gs1(data,
                new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(170), Unit.FromMm(50))));
            Assert.Contains("GS116", error.Message);
        });
        Assert.Empty(Assert.Single(recorder.ToRenderedReport().Pages).Primitives);
    }

    [Theory]
    [InlineData(Gs1Target.Code128)]
    [InlineData(Gs1Target.DataMatrix)]
    [InlineData(Gs1Target.DigitalLinkQr)]
    [InlineData(Gs1Target.DigitalLinkDataMatrix)]
    public async Task PaginateAsync_Gs1Elements_MatchesCanvasAtAllQuarterTurns(Gs1Target target)
    {
        bool linear = target == Gs1Target.Code128;
        var profile = linear ? Gs1Profile.GeneralDistribution : Gs1Profile.RetailPointOfSale;
        bool link = target is Gs1Target.DigitalLinkQr or Gs1Target.DigitalLinkDataMatrix;
        var resolver = new Gs1DigitalLink("https://example.org");
        var data = Gs1Validator.Parse(link ? "(01)09520123456788(10)A/B%?&(21)00123(11)240229(15)261231(17)271231" : Label,
            target, profile).EnsureValid();
        var encoded = Gs1Encoder.Encode(data, digitalLink: resolver).Geometry!;
        double width = linear ? 144 : encoded.ViewBoxWidth * 0.6;
        double height = linear ? 42 : encoded.ViewBoxHeight * 0.6;
        Rectangle Area(int i)
        {
            (double w, double h) = i % 2 == 0 ? (width, height) : (height, width);
            return new(Unit.FromMm(80 + i % 2 * 160 - w / 2), Unit.FromMm(80 + i / 2 * 160 - h / 2),
                Unit.FromMm(w), Unit.FromMm(h));
        }

        var report = ReportBuilder.Create("Labels")
            .UseDigitalLink(resolver.BaseAddress)
            .Page(p => p.CustomPaper("Sheet", 320, 320).Margins(0))
            .DataSource("Items", new[] { new { Lot = link ? "A/B%?&" : "ABC1" } }).DetailDataSet("Items")
            .Detail(d =>
            {
                d.Height(319);
                for (int i = 0; i < 4; i++)
                {
                    var box = Area(i);
                    if (link)
                    {
                        d.DigitalLink(fields => fields.Value("17", "271231").Value("21", "00123")
                            .Value("01", "09520123456788").Bind("10", "Fields.Lot").Value("15", "261231").Value("11", "240229"),
                            target == Gs1Target.DigitalLinkQr ? BarcodeSymbology.QrCode : BarcodeSymbology.DataMatrix,
                            BarcodeApplicationProfile.RetailPointOfSale)
                            .Bounds(box.X.ToMm(), box.Y.ToMm(), box.Width.ToMm(), box.Height.ToMm()).Angle(i * 90);
                        continue;
                    }
                    var item = linear ? d.Barcode("") : d.DataMatrix("");
                    item.Gs1(new Gs1Definition
                    {
                        Profile = linear ? BarcodeApplicationProfile.GeneralDistribution : BarcodeApplicationProfile.RetailPointOfSale,
                        Fields = new(new Gs1Field[] { new("01", "09520123456788"), new("10", "Fields.Lot", true), new("21", "12345") })
                    }).Bounds(box.X.ToMm(), box.Y.ToMm(), box.Width.ToMm(), box.Height.ToMm()).Angle(i * 90);
                }
            }).Build();
        var document = await report.PaginateAsync();
        Assert.Empty(document.Diagnostics);
        var original = Assert.Single(document.Pages);
        var bars = original.Primitives.OfType<DrawRectanglePrimitive>().Select(r => r.Bounds).ToArray();
        Assert.Equal(encoded.Bars.Count * 4, bars.Length);
        var captions = original.Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal(linear ? 4 : 0, captions.Length);
        Assert.All(captions, caption => Assert.Equal(Label, caption.Text));

        using var metrics = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(metrics);
        recorder.DrawPage(report.Definition.PageSetup, page =>
        {
            for (int i = 0; i < 4; i++) page.Gs1(data, Area(i), i * 90, digitalLink: resolver);
        });
        using var file = new MemoryStream();
        RenderedReportFile.Save(recorder.ToRenderedReport(), file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file);
        var page = package.GetPage(0);
        Assert.Equal(bars, page.Primitives.OfType<DrawRectanglePrimitive>().Select(r => r.Bounds).ToArray());
        if (Environment.GetEnvironmentVariable("OMNIREPORT_DATAMATRIX_DIR") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        var prefix = Path.Combine(directory, $"Gs1{target}");
        File.WriteAllBytes(prefix + ".repdoc", file.ToArray());
        File.WriteAllText(prefix + ".svg", new SvgExporter().RenderPage(original).SvgMarkup);
        File.WriteAllBytes(prefix + ".pdf", new SkiaPdfExporter().ExportToBytes(document));
        using var skia = new SkiaRenderingContext(254);
        using var gdi = new GdiRenderingContext(254);
        RenderedReportPlayer.PlayPage(page, skia);
        RenderedReportPlayer.PlayPage(page, gdi);
        File.WriteAllBytes(prefix + ".skia.png", skia.GetPagePng(0));
        Assert.Single(gdi.Pages).Save(prefix + ".gdi.png", System.Drawing.Imaging.ImageFormat.Png);
    }
}
