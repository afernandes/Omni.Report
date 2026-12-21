using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class SymbolRotationTests
{
    [Theory]
    [InlineData(45)]
    [InlineData(-90)]
    [InlineData(360)]
    public void Angle_InvalidTurn_RejectsImagesAndCodes(double angle)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportBuilder.Create("Label")
            .Detail(d => d.Barcode("'AB'").Angle(angle)).Build());
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportBuilder.Create("Image")
            .Detail(d => d.Image(bytes: [1]).Angle(angle)).Build());
    }

    [Fact]
    public async Task PaginateAsync_BoundAngle_ValidatesEveryRecord()
    {
        static Report Create(int last) => ReportBuilder.Create("Boxes")
            .DataSource("Boxes", new[] { new { Turn = 90 }, new { Turn = last } }).DetailDataSet("Boxes")
            .Detail(d => d.Height(80).Barcode("'BOX'").Bounds(0, 0, 20, 80).Bind("Angle", "Fields.Turn")).Build();
        var report = await Create(270).PaginateAsync();
        Assert.Equal([90d, 270d], report.Pages.SelectMany(p => p.Primitives)
            .OfType<DrawTextPrimitive>().Select(t => t.Style.Angle).ToArray());
        await Assert.ThrowsAsync<LayoutExpressionValidationException>(() => Create(45).PaginateAsync());
    }

    [Theory]
    [InlineData(ImageSizing.Fit)]
    [InlineData(ImageSizing.Fill)]
    [InlineData(ImageSizing.Stretch)]
    [InlineData(ImageSizing.Native)]
    public void Compute_QuarterTurn_PreservesCropAndClipInLocalAxes(ImageSizing sizing)
    {
        var bounds = new Rectangle(new(13), new(27), new(101), new(205));
        var local = new Rectangle(Unit.Zero, Unit.Zero, bounds.Height, bounds.Width);
        var original = ImageSizingMath.Compute(sizing, local, 200, 60);
        var rotated = ImageSizingMath.Compute(sizing, bounds, 200, 60, 90);
        var dest = original.Dest;
        var expected = new Rectangle(bounds.Right - dest.Bottom, bounds.Y + dest.X, dest.Height, dest.Width);
        Assert.Equal(original with { Dest = expected }, rotated);
    }
}
