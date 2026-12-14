using Reporting.Designer.Blazor.Features.Selection;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class SelectionGeometryTests
{
    [Theory]
    [InlineData(Arrange.Op.AlignLeft, 0, 0, 0)]
    [InlineData(Arrange.Op.AlignTop, 0, 0, 0)]
    [InlineData(Arrange.Op.AlignRight, 120, 110, 100)]
    [InlineData(Arrange.Op.AlignBottom, 120, 110, 100)]
    [InlineData(Arrange.Op.AlignHCenter, 45, 40, 35)]
    [InlineData(Arrange.Op.AlignVCenter, 45, 40, 35)]
    [InlineData(Arrange.Op.DistributeH, 0, 45, 100)]
    [InlineData(Arrange.Op.DistributeV, 0, 45, 100)]
    public void Positions_UnequalSizes_PreservesInputOrderAndOtherAxis(
        Arrange.Op operation, int first, int second, int third)
    {
        Rectangle[] items = [Square(100, 30), Square(0, 10), Square(20, 20)];
        var positions = SelectionGeometry.Positions(operation, items, useGroupBounds: false);
        var horizontal = operation is Arrange.Op.AlignLeft or Arrange.Op.AlignRight
            or Arrange.Op.AlignHCenter or Arrange.Op.DistributeH;

        Assert.Equal(new[] { third, first, second }, positions.Select(p => (horizontal ? p.X : p.Y).Mils));
        Assert.Equal(new[] { 100, 0, 20 }, positions.Select(p => (horizontal ? p.Y : p.X).Mils));
    }

    [Fact]
    public void Compute_AsymmetricSelection_PreservesGroupCenterInPropertyPanel()
    {
        Rectangle[] items = [Square(0, 10), Square(20, 20), Square(100, 30)];
        var positions = Arrange.Compute(Arrange.Op.AlignHCenter, items);
        Assert.Equal(new[] { 60, 55, 50 }, positions.Select(p => p.X.Mils));
    }

    [Fact]
    public void Positions_FractionalGap_PreservesRoundingForEachSurface()
    {
        Rectangle[] items = [Square(0, 10), Square(12, 10), Square(29, 10), Square(38, 10)];
        var canvas = SelectionGeometry.Positions(Arrange.Op.DistributeH, items, useGroupBounds: false);
        var panel = Arrange.Compute(Arrange.Op.DistributeH, items);
        Assert.Equal(new[] { 0, 13, 26, 39 }, canvas.Select(p => p.X.Mils));
        Assert.Equal(new[] { 0, 12, 24, 36 }, panel.Select(p => p.X.Mils));
    }

    private static Rectangle Square(int start, int length) => new(new(start), new(start), new(length), new(length));
}
