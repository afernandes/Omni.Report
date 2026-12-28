using Reporting.Layout.Primitives;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Printing.WindowsSpooler.Tests;

[Collection("Windows print spooler")]
public sealed class Pdf417LabelTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public async Task Record_ShippingLabels_MatchCodeFirstAndPrint(int angle)
    {
        var sample = new Sample40_Shipping(angle);
        await LabelOutputVerifier.VerifyAsync(sample, $"40-{angle}", "OMNIREPORT_PDF417_DIR");
    }

    [Fact]
    public async Task Record_FixedGrid_PreservesEachTrackingNumberAndEveryBar()
    {
        var sample = new Sample40_Shipping(fixedGrid: true);
        using var metrics = new SkiaRenderingContext();
        var code = await sample.Build().PaginateAsync();
        var canvas = sample.Record(metrics);
        Assert.Empty(code.Diagnostics);
        Assert.Equal(3, code.Pages.Count);
        Assert.Equal(code.Pages.Count, canvas.Pages.Count);
        for (int i = 0; i < code.Pages.Count; i++)
        {
            var page = code.Pages[i];
            Assert.Contains(page.Primitives.OfType<DrawTextPrimitive>(), t => t.Text == $"OMNI-SHIP-{i + 1:D6}");
            var bars = page.Primitives.OfType<DrawRectanglePrimitive>().ToArray();
            Assert.Equal(396, bars.Length);
            Assert.Equal(bars.Select(b => (b.Bounds, b.Fill, b.Pen)),
                canvas.Pages[i].Primitives.OfType<DrawRectanglePrimitive>().Select(b => (b.Bounds, b.Fill, b.Pen)));
        }
    }
}
