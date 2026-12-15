using Xunit;

namespace Reporting.Printing.Tests;

public sealed class PrintPageSelectionTests
{
    [Fact]
    public void Enumerate_RangeAndCopies_RespectsCollationAndDriverCopies()
    {
        var job = new PrintOptions("Test") { PageRange = (2, 3), Copies = 2 };
        Assert.Equal(new[] { 1, 2, 1, 2 }, PrintPageSelection.Enumerate(4, job));
        Assert.Equal(new[] { 1, 1, 2, 2 }, PrintPageSelection.Enumerate(4, job with { Collate = false }));
        Assert.Equal(new[] { 1, 2 }, PrintPageSelection.Enumerate(4, job, includeCopies: false));
        Assert.Empty(PrintPageSelection.Enumerate(0, new PrintOptions("Test")));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(1, 4, 1)]
    [InlineData(1, 3, 0)]
    [InlineData(1, 3, 32768)]
    public void Enumerate_InvalidOptions_RejectsBeforeSendingPages(int first, int last, int copies)
    {
        var job = new PrintOptions("Test") { PageRange = (first, last), Copies = copies };
        Assert.Throws<ArgumentOutOfRangeException>(() => PrintPageSelection.Enumerate(3, job));
    }
}
