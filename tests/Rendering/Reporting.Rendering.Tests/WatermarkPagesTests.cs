using Reporting.Paper;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed class WatermarkPagesTests
{
    [Fact]
    public void Matches_OnePage_MatchesBothEndsAndOdd()
    {
        Assert.True(WatermarkPages.First.Matches(1));
        Assert.True(WatermarkPages.Last.Matches(1, 1));
        Assert.True(WatermarkPages.Odd.Matches(1));
        Assert.False(WatermarkPages.Even.Matches(1));
        Assert.True(WatermarkPages.Even.Matches(2));
        Assert.True(WatermarkPages.All.Matches(5));
    }

    [Fact]
    public void Matches_OverlappingRanges_PreservesPhysicalNumbersWithoutExpanding()
    {
        var pages = new WatermarkPages(" 5, 3-4, 1, 3, 10-2147483647, 12 ");
        Assert.Equal("1,3-5,10-2147483647", pages.Selection);
        Assert.Equal(pages, new WatermarkPages(pages.Selection));
        Assert.Equal(new[] { 3, 4 }, Enumerable.Range(2, 3).Where(i => pages.Matches(i, 5)));
        Assert.True(pages.Matches(int.MaxValue));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("5-2")]
    [InlineData("-1")]
    [InlineData("1,,2")]
    [InlineData("2-")]
    [InlineData("1-2-3")]
    [InlineData("2147483648")]
    public void Constructor_InvalidRange_RejectsInput(string selection)
        => Assert.Throws<FormatException>(() => new WatermarkPages(selection));

    [Fact]
    public void Matches_InvalidContext_RejectsInput()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WatermarkPages.First.Matches(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => WatermarkPages.Last.Matches(4, 3));
        Assert.Throws<InvalidOperationException>(() => WatermarkPages.Last.Matches(1));
    }
}
