using Reporting.Layout;
using Reporting.Rendering.Gdi;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Styling;
using Xunit;

namespace Reporting.Printing.WindowsSpooler.Tests;

public sealed class ReceivablesPrintTests
{
    [Fact]
    public async Task PlayPage_ReopenedReceivables_RendersThemedFillAndNegativeText()
    {
        var catalog = new ReportThemeCatalog("Demo", [Sample35_Receivables.Theme("Ocean", "1", Color.Blue)]);
        var run = Sample35_Receivables.Build(12).WithTheme(catalog, "Ocean", "1");
        using var stream = new MemoryStream();
        RenderedReportFile.Save(await run.PaginateAsync(), stream);
        stream.Position = 0;
        var page = Assert.Single(RenderedReportFile.Load(stream).Pages);
        using var bitmap = new System.Drawing.Bitmap(1680, 2400);
        bitmap.SetResolution(203, 203);
        using var graphics = System.Drawing.Graphics.FromImage(bitmap);
        graphics.Clear(System.Drawing.Color.White);
        using var context = new GdiRenderingContext(graphics);
        RenderedReportPlayer.PlayPage(page, context);
        graphics.Flush();
        int blue = 0, red = 0;
        for (int y = 0; y < bitmap.Height; y += 2)
        {
            for (int x = 0; x < bitmap.Width; x += 2)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.B > 200 && pixel.R < 50) blue++;
                if (pixel.R > 200 && pixel.B < 50) red++;
            }
        }
        Assert.True(blue > 1000);
        Assert.True(red > 20);
    }
}
