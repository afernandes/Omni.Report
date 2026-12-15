using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Xunit;

namespace Reporting.Printing.WindowsSpooler.Tests;

public sealed class RollPaperTests
{
    [Fact]
    public void ResolvePaperSize_ContinuousPage_UsesContentAndMarginUnlessFixedPaperIsRequested()
    {
        using var canvas = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        canvas.BeginPage(new PhysicalPageSetup(PaperSize.Thermal80, Margins: Thickness.Uniform(new Unit(200))));
        canvas.DrawRectangle(new Rectangle(Unit.Zero, Unit.Zero, new Unit(100), new Unit(800)), null, BrushStyle.Black);
        canvas.EndPage();
        var page = Assert.Single(canvas.Pages);

        Assert.Equal(100, WindowsSpoolerPrinter.ResolvePaperSize(page, null).Height);
        var narrow = WindowsSpoolerPrinter.ResolvePaperSize(page, PaperSize.Thermal58);
        Assert.Equal(100, narrow.Height);
        Assert.Equal(228, narrow.Width);
        Assert.Equal(1100, WindowsSpoolerPrinter.ResolvePaperSize(page, PaperSize.Letter).Height);
        Assert.True(page.PageSetup.IsContinuous);
    }
}
