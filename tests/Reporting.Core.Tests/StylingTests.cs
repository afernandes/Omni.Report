using FluentAssertions;
using Reporting.Common;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Core.Tests;

public class StylingTests
{
    [Fact]
    public void Color_from_argb_and_rgb_helpers()
    {
        var c = Color.FromArgb(128, 10, 20, 30);
        c.A.Should().Be(128);
        c.R.Should().Be(10);

        var rgb = Color.FromRgb(1, 2, 3);
        rgb.A.Should().Be(255);
    }

    [Fact]
    public void Color_to_string_returns_hex()
    {
        Color.Black.ToString().Should().Be("#000000");
    }

    [Fact]
    public void Color_predefined_constants()
    {
        Color.Transparent.A.Should().Be(0);
        Color.White.R.Should().Be(255);
        Color.Red.R.Should().Be(255);
        Color.Green.G.Should().Be(128);
        Color.Blue.B.Should().Be(255);
        Color.Gray.R.Should().Be(128);
        Color.LightGray.R.Should().Be(211);
    }

    [Fact]
    public void Font_default_and_mutations()
    {
        Font.Default.Family.Should().Be("Arial");
        Font.Default.Size.Should().Be(10);

        var bigger = Font.Default.WithSize(16);
        bigger.Size.Should().Be(16);
        bigger.Family.Should().Be("Arial");

        var bold = Font.Default.AddStyle(FontStyle.Bold);
        bold.Style.Should().HaveFlag(FontStyle.Bold);

        var italic = bold.WithStyle(FontStyle.Italic);
        italic.Style.Should().Be(FontStyle.Italic);
    }

    [Fact]
    public void Border_uniform_with_side()
    {
        var side = new BorderSide(BorderLineStyle.Dashed, 1.Pt(), Color.Gray);
        var border = Border.Uniform(side);
        border.Left.Should().Be(side);
        border.Top.Should().Be(side);
        border.Right.Should().Be(side);
        border.Bottom.Should().Be(side);
    }

    [Fact]
    public void Border_none_constant()
    {
        Border.None.Left.IsVisible.Should().BeFalse();
        Border.None.Top.IsVisible.Should().BeFalse();
        Border.None.Right.IsVisible.Should().BeFalse();
        Border.None.Bottom.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void Style_default_has_left_alignment_top_word_wrap()
    {
        var s = Style.Default;
        s.HorizontalAlignment.Should().Be(HorizontalAlignment.Left);
        s.VerticalAlignment.Should().Be(VerticalAlignment.Top);
        s.WordWrap.Should().BeTrue();
        s.Font.Should().BeNull();
    }

    [Fact]
    public void Style_with_record_mutation()
    {
        var s = new Style(
            Font: Font.Default.WithSize(12),
            ForeColor: Color.Red,
            BackgroundColor: Color.White,
            Border: Border.None,
            Padding: Thickness.Uniform(1.Mm()),
            HorizontalAlignment: HorizontalAlignment.Right,
            VerticalAlignment: VerticalAlignment.Middle,
            WordWrap: false,
            Format: "C2");
        s.Format.Should().Be("C2");
        s.WordWrap.Should().BeFalse();
        s.HorizontalAlignment.Should().Be(HorizontalAlignment.Right);
    }
}
