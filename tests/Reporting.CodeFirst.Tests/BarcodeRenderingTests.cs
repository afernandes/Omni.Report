using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class BarcodeRenderingTests
{
    [Fact]
    public async Task PaginateAsync_RepeatedInvalidValues_ReportsOnceAndRendersNextValidRecord()
    {
        var report = ReportBuilder.Create("Labels")
            .DataSource("Items", new[] { new { Value = "secret" }, new { Value = "secret" }, new { Value = "590123412345" } })
            .DetailDataSet("Items")
            .Detail(d => d.Height(20).Barcode("Fields.Value", BarcodeSymbology.Ean13).Bounds(0, 0, 50, 20))
            .Build();
        var output = await report.PaginateAsync();
        var warning = Assert.Single(output.Diagnostics, w => w.Code == "BAR002");
        Assert.DoesNotContain("secret", warning.Message);
        var caption = Assert.Single(output.Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>());
        Assert.Equal("5901234123457", caption.Text);
    }

    [Theory]
    [InlineData(0, 0, 250, 1000, 500)]
    [InlineData(90, 250, 0, 500, 1000)]
    [InlineData(180, 0, 250, 1000, 500)]
    [InlineData(270, 250, 0, 500, 1000)]
    public void Proportional_Rectangle_CentersWithoutStretching(int angle, int x, int y, int width, int height)
    {
        var layout = BarcodeLayout.Proportional(new Rectangle(new(0), new(0), new(1000), new(1000)), angle, 20, 10);
        Assert.Null(layout.Caption);
        Assert.Equal(new Rectangle(new(x), new(y), new(width), new(height)),
            Assert.Single(layout.Project([(0, 0, 1, 1)])));
    }
}
