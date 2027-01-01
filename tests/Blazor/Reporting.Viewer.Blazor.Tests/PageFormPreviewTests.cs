using System.Text;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Paper;
using SkiaSharp;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public sealed class PageFormPreviewTests
{
    [Theory]
    [InlineData(PageFormDestination.Preview, true, false, false)]
    [InlineData(PageFormDestination.Export, false, true, false)]
    [InlineData(PageFormDestination.Print, false, false, true)]
    public void Render_IndependentDestinations_SeparatesPreviewDownloadAndPrint(
        PageFormDestination destinations, bool preview, bool download, bool print)
    {
        using var artwork = new SKBitmap(8, 8);
        artwork.Erase(SKColors.Red);
        using var bytes = artwork.Encode(SKEncodedImageFormat.Png, 100);
        var setup = new PhysicalPageSetup(new PaperSize("Sheet", Unit.FromInch(1), Unit.FromInch(1)))
        {
            Form = new PageForm(bytes.ToArray()) { Destinations = destinations }
        };
        var page = new RenderedPage(1, setup, default);
        var report = new RenderedReport("Sheet", new([page]));
        var output = BrowserReportOutput.Default;
        Assert.Equal(preview, output.RenderSvg(page).SvgMarkup.Contains("<image", StringComparison.Ordinal));
        using var surface = SKBitmap.Decode(output.RenderPng(page, 96).Png);
        Assert.Equal(preview ? SKColors.Red : SKColors.White, surface.GetPixel(48, 48));
        Assert.Equal(download, HasImage(output.CreatePdf("Sheet")));
        Assert.Equal(print, HasImage(output.CreatePrintPdf("Sheet")));

        bool HasImage(IReportExporter exporter) =>
            Encoding.Latin1.GetString(exporter.ExportToBytes(report)).Contains("/Subtype /Image", StringComparison.Ordinal);
    }
}
