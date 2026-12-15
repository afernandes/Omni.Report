using FluentAssertions;
using Reporting.Geometry;
using Reporting.Rendering;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Tests;

public class StyleAbstractionTests
{
    [Fact]
    public void TextStyle_default_is_arial_10_black()
    {
        TextStyle.Default.Font.Family.Should().Be("Arial");
        TextStyle.Default.Font.Size.Should().Be(10);
        TextStyle.Default.ForeColor.Should().Be(Color.Black);
    }

    [Fact]
    public void TextStyle_with_methods()
    {
        var s = TextStyle.Default.WithFont(new Font("Verdana", 12)).WithColor(Color.Red);
        s.Font.Family.Should().Be("Verdana");
        s.ForeColor.Should().Be(Color.Red);
    }

    [Fact]
    public void PenStyle_visibility()
    {
        PenStyle.Default.IsVisible.Should().BeTrue();
        new PenStyle(Color.Black, Unit.Zero).IsVisible.Should().BeFalse();
        new PenStyle(Color.Black, 1.Pt(), BorderLineStyle.None).IsVisible.Should().BeFalse();
        PenStyle.Thin.Thickness.Should().Be(Unit.FromPoint(0.25));
    }

    [Fact]
    public void PenStyle_from_border_side_returns_null_when_invisible()
    {
        PenStyle.FromBorderSide(BorderSide.None).Should().BeNull();
        PenStyle.FromBorderSide(new BorderSide(BorderLineStyle.Solid, 1.Pt(), Color.Black))
            .Should().NotBeNull();
    }

    [Fact]
    public void BrushStyle_visibility()
    {
        BrushStyle.Black.IsVisible.Should().BeTrue();
        BrushStyle.Transparent.IsVisible.Should().BeFalse();
        new BrushStyle(Color.FromArgb(0, 1, 2, 3)).IsVisible.Should().BeFalse();
    }
}
