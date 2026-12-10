using System.Drawing;
using Reporting.Paper;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed class WatermarkLayoutTests
{
    [Theory]
    [InlineData(100, 200, WatermarkRotation.ForwardDiagonal, -63.435)]
    [InlineData(200, 100, WatermarkRotation.ForwardDiagonal, -26.565)]
    [InlineData(100, 200, WatermarkRotation.BackwardDiagonal, 63.435)]
    [InlineData(200, 100, WatermarkRotation.BackwardDiagonal, 26.565)]
    [InlineData(200, 100, WatermarkRotation.Custom, 45)]
    [InlineData(100, 200, WatermarkRotation.Custom, 45)]
    [InlineData(100, 200, WatermarkRotation.Horizontal, 0)]
    [InlineData(100, 200, WatermarkRotation.Vertical, -90)]
    public void Angle_PageOrientation_UsesSelectedRotation(float width, float height, WatermarkRotation rotation, double expected)
    {
        var mark = new WatermarkText("DRAFT") { Angle = 45, Rotation = rotation };
        var angle = WatermarkLayout.Angle(mark, new RectangleF(0, 0, width, height));
        Assert.Equal(expected, angle, precision: 3);
    }

    [Fact]
    public void Configure_InvalidAppearance_RejectsNonFiniteAndOutOfRangeValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkText("Draft") { Opacity = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkText("Draft") { Opacity = 1.1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkImage(default) { Scale = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new WatermarkImage(default) { Angle = double.PositiveInfinity });
    }
}
