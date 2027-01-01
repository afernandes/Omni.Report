using System.Text;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Output.Image;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Paper;
using Reporting.Rendering.Skia;
using SkiaSharp;
using Xunit;

namespace Reporting.Output.Tests;

public sealed class PageFormOutputTests
{
    [Theory]
    [InlineData(PageFormDestination.Digital, true, true, false)]
    [InlineData(PageFormDestination.Print, false, false, true)]
    [InlineData(PageFormDestination.Preview, true, false, false)]
    [InlineData(PageFormDestination.Export, false, true, false)]
    [InlineData(PageFormDestination.All, true, true, true)]
    [InlineData(PageFormDestination.DesignOnly, false, false, false)]
    public void Export_ReopenedPage_ComposesOnlyForRequestedOperations(
        PageFormDestination destinations, bool preview, bool export, bool print)
    {
        using var bitmap = new SKBitmap(8, 8);
        bitmap.Erase(SKColors.Red);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var setup = new PhysicalPageSetup(new PaperSize("Sheet", Unit.FromInch(1), Unit.FromInch(1)))
        {
            Form = new PageForm(data.ToArray()) { Destinations = destinations }
        };
        var page = new RenderedPage(1, setup, default);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Sheet", new([page])), stream);
        stream.Position = 0;
        var report = RenderedReportFile.Load(stream);
        var restored = Assert.Single(report.Pages);
        var screen = new SvgExporter { FormDestination = PageFormDestination.Preview };
        Assert.Equal(preview, screen.RenderPage(restored).SvgMarkup.Contains("<image", StringComparison.Ordinal));
        Assert.Equal(export, new SvgExporter().RenderPage(restored).SvgMarkup.Contains("<image", StringComparison.Ordinal));
        using var png = SKBitmap.Decode(new PngImageExporter(96).ExportToBytes(report));
        Assert.Equal(export, png.GetPixel(48, 48) == SKColors.Red);

        var options = new PdfExportOptions();
        var printing = options.ForPurpose(PdfPurpose.Print);
        Assert.Equal(print, ContainsImage(new SkiaPdfExporter(printing).ExportToBytes(report)));
        Assert.Equal(export, ContainsImage(new SkiaPdfExporter(options).ExportToBytes(report)));
        Assert.Equal(export, ContainsImage(new SkiaPdfExporter(printing.ForPurpose(PdfPurpose.Download)).ExportToBytes(report)));
        Assert.False(ContainsImage(new SkiaPdfExporter(options.ForPrinting(PaperMode.PreprintedPaper)).ExportToBytes(report)));
        Assert.Equal(destinations != PageFormDestination.DesignOnly,
            ContainsImage(new SkiaPdfExporter(options.ForPrinting(PaperMode.PlainPaper)).ExportToBytes(report)));
        Assert.False(ContainsImage(new SkiaPdfExporter(options with { IncludePageForm = false }).ExportToBytes(report)));
        using var direct = new MemoryStream();
        using (var context = printing.CreateCanvasContext(direct, "Sheet", leaveOpen: true))
        {
            RenderedReportPlayer.Play(report, context);
        }
        Assert.Equal(print, ContainsImage(direct.ToArray()));
    }

    [Fact]
    public async Task ExportPagesAsync_ConcurrentPaperChoices_LeavesIndexedArtworkIntact()
    {
        var bytes = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=");
        var setup = PhysicalPageSetup.A4Portrait with
        {
            Form = new PageForm(bytes) { Destinations = PageFormDestination.Digital }
        };
        using var stream = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Sheets", new([new RenderedPage(1, setup, default)])), stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        var defaults = new PdfExportOptions();
        var results = await Task.WhenAll(
            Export(defaults.ForPrinting(PaperMode.PlainPaper)),
            Export(defaults.ForPrinting(PaperMode.PreprintedPaper)),
            Export(defaults.ForPrinting(PaperMode.UseDocumentSettings)),
            Export(defaults));
        Assert.Equal(new[] { true, false, false, true }, results);
        using var original = package.OpenPages();
        Assert.Equal(PageFormDestination.Digital, original[0].PageSetup.Form!.Destinations);

        Task<bool> Export(PdfExportOptions options) => Task.Run(async () =>
        {
            using var reader = package.OpenPages();
            using var output = new MemoryStream();
            await new SkiaPdfExporter(options).ExportPagesAsync(package.Name, reader, output);
            return ContainsImage(output.ToArray());
        });
    }

    private static bool ContainsImage(byte[] pdf) =>
        Encoding.Latin1.GetString(pdf).Contains("/Subtype /Image", StringComparison.Ordinal);
}
