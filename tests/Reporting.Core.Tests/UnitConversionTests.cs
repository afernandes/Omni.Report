using FluentAssertions;
using Reporting.Common;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Core.Tests;

public class UnitConversionTests
{
    [Fact]
    public void Point_and_pixel_conversions()
    {
        Unit.FromPoint(72).ToInches().Should().BeApproximately(1, 0.001);
        Unit.FromInch(1).ToPoints().Should().BeApproximately(72, 0.001);
        Unit.FromPixels(96, 96).ToInches().Should().BeApproximately(1, 0.001);
        Unit.FromInch(1).ToPixels(96).Should().BeApproximately(96, 0.001);
    }

    [Fact]
    public void Cm_conversions()
    {
        Unit.FromCm(2.54).ToInches().Should().BeApproximately(1, 0.001);
        Unit.FromInch(1).ToCm().Should().BeApproximately(2.54, 0.001);
    }

    [Fact]
    public void Division_and_negation()
    {
        var u = 100.Mm();
        (u / 2).Mils.Should().Be(u.Mils / 2);
        (-u).Mils.Should().Be(-u.Mils);
    }

    [Fact]
    public void Multiply_by_double()
    {
        var u = 10.Mm();
        (u * 0.5).Mils.Should().Be((int)Math.Round(u.Mils * 0.5));
    }

    [Fact]
    public void Comparable_and_string()
    {
        Unit.Zero.CompareTo(10.Mm()).Should().BeLessThan(0);
        10.Mm().ToString().Should().Contain("mm");
    }

    [Fact]
    public void Point_origin_and_size_empty()
    {
        Point.Origin.X.Should().Be(Unit.Zero);
        Size.Empty.IsEmpty.Should().BeTrue();
        (Point.Origin + new Size(10.Mm(), 5.Mm())).X.Should().Be(10.Mm());
        (Point.Origin - new Size(10.Mm(), 5.Mm())).X.Should().Be(-10.Mm());
    }

    [Fact]
    public void Size_arithmetic()
    {
        var a = new Size(20.Mm(), 10.Mm());
        var b = new Size(5.Mm(), 3.Mm());
        // Mils-based conversions can drift by 1 mil; assert via mm with tolerance.
        (a + b).Width.ToMm().Should().BeApproximately(25, 0.1);
        (a - b).Width.ToMm().Should().BeApproximately(15, 0.1);
    }

    [Fact]
    public void Rectangle_helpers()
    {
        Rectangle.Empty.Width.Should().Be(Unit.Zero);
        var r = Rectangle.FromLocationSize(new Point(5.Mm(), 5.Mm()), new Size(10.Mm(), 10.Mm()));
        r.X.Should().Be(5.Mm());
        r.Size.Width.Should().Be(10.Mm());
        r.Location.X.Should().Be(5.Mm());
    }

    [Fact]
    public void Thickness_zero_constant()
    {
        Thickness.Zero.Left.Should().Be(Unit.Zero);
        Thickness.Zero.Horizontal.Should().Be(Unit.Zero);
    }
}
