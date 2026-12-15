using FluentAssertions;
using Reporting.Geometry;
using Reporting.Rendering;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Tests;

public class AverageWidthTextMeasurerTests
{
    [Fact]
    public void Empty_text_yields_zero_width_and_one_line_height()
    {
        var m = new AverageWidthTextMeasurer();
        var size = m.Measure(string.Empty, TextStyle.Default);
        size.Width.Should().Be(Unit.Zero);
        size.Height.Mils.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Width_proportional_to_character_count_when_no_max_width()
    {
        var m = new AverageWidthTextMeasurer();
        var style = TextStyle.Default;
        var short5 = m.Measure(new string('a', 5), style);
        var long10 = m.Measure(new string('a', 10), style);
        long10.Width.Mils.Should().BeGreaterThan(short5.Width.Mils);
    }

    [Fact]
    public void Wraps_to_multiple_lines_when_word_wrap_and_max_width()
    {
        var m = new AverageWidthTextMeasurer();
        var style = TextStyle.Default;
        var wrapped = m.Measure(new string('x', 200), style, maxWidth: 20.Mm());
        var single = m.Measure(new string('x', 5), style, maxWidth: 20.Mm());
        wrapped.Height.Mils.Should().BeGreaterThan(single.Height.Mils);
    }

    [Fact]
    public void No_wrap_when_word_wrap_false()
    {
        var m = new AverageWidthTextMeasurer();
        var style = TextStyle.Default with { WordWrap = false };
        var noWrap = m.Measure(new string('a', 100), style, maxWidth: 5.Mm());
        // Without wrap, height stays at one line.
        var oneLine = m.Measure("a", style);
        noWrap.Height.Should().Be(oneLine.Height);
    }

    [Fact]
    public void Zero_max_width_returns_zero_width()
    {
        var m = new AverageWidthTextMeasurer();
        var size = m.Measure("hello", TextStyle.Default, maxWidth: Unit.Zero);
        size.Width.Should().Be(Unit.Zero);
    }

    [Fact]
    public void Implements_text_measurer_interface()
    {
        ITextMeasurer m = new AverageWidthTextMeasurer();
        m.Should().NotBeNull();
        m.Measure("test", TextStyle.Default).Width.Mils.Should().BeGreaterThan(0);
    }
}
