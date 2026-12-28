using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Printing.WindowsSpooler.Tests;

[Collection("Windows print spooler")]
public sealed class Gs1LabelTests
{
    [Theory]
    [InlineData("37")]
    [InlineData("38")]
    [InlineData("39")]
    public async Task Record_SerializedLabels_MatchCodeFirstAndPrint(string number)
    {
        var example = Gs1LabelExample.All.Single(e => e.Number == number);
        await LabelOutputVerifier.VerifyAsync(example, number, "OMNIREPORT_DATAMATRIX_DIR");
    }
}
