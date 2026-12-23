using Reporting.Barcode.Gs1;
using Xunit;

namespace Reporting.Barcode.Tests;

public sealed class Gs1EncoderTests
{
    private const string Product = "(01)09520123456788";

    [Fact]
    public void Encode_LeadingFnc1_IncludesOverheadInMatrixSelection()
    {
        var plain = DataMatrixEncoder.Encode("0109520123456788");
        var data = Gs1Validator.Parse(Product);
        var matrix = Gs1Encoder.Encode(data).Geometry!;
        Assert.Equal(8, plain.DataCodewords);
        Assert.Equal(9, matrix.DataCodewords);
        Assert.True(matrix.Capacity > plain.Capacity);
        Assert.Equal("BAR003", Gs1Encoder.Encode(data, new() { Columns = 14, Rows = 14 }).ErrorCode);
        Assert.Equal("BAR002", Gs1Encoder.Encode(data, new() { QuietZoneModules = 0 }).ErrorCode);
        var mixed = Gs1Encoder.Encode(Gs1Validator.Parse(Product + "(10)AB(21)12"));
        Assert.Equal(15, mixed.Geometry!.DataCodewords);
    }

    [Fact]
    public void Encode_NumericProduct_PacksPairsAndReservesTenModules()
    {
        var result = Gs1Encoder.Encode(Gs1Validator.Parse(Product, Gs1Target.Code128));
        Assert.Equal(BarcodeFamily.Linear, result.Family);
        var geometry = result.Geometry!;
        // Start C, FNC1, eight pairs, check character, stop and two quiet zones.
        Assert.Equal(11 * 11 + 13 + 20, geometry.ViewBoxWidth);
        Assert.Equal(10, geometry.Bars.Min(b => b.X));
        Assert.Equal(10, geometry.ViewBoxWidth - geometry.Bars.Max(b => b.X + b.Width));
    }

    [Fact]
    public void Encode_LengthBoundary_CountsSeparatorButNotLeadingFnc1()
    {
        const string label = Product + "(10)ABCDEFGHIJKLMNOPQRST(21)1234567";
        Assert.NotNull(Gs1Encoder.Encode(Gs1Validator.Parse(label, Gs1Target.Code128)).Geometry);
        Assert.Equal("GS115", Gs1Encoder.Encode(Gs1Validator.Parse(label + "8", Gs1Target.Code128)).ErrorCode);
        Assert.NotNull(Gs1Encoder.Encode(Gs1Validator.Parse(label + "8")).Geometry);
    }

    [Theory]
    [InlineData(Gs1Target.Code128, Gs1Profile.None, 165.1, 30, null)]
    [InlineData(Gs1Target.Code128, Gs1Profile.None, 165.2, 30, "GS116")]
    [InlineData(Gs1Target.Code128, Gs1Profile.GeneralDistribution, 100, 31.74, "GS118")]
    [InlineData(Gs1Target.Code128, Gs1Profile.GeneralDistribution, 100, 31.75, null)]
    [InlineData(Gs1Target.Code128, Gs1Profile.GeneralDistribution, 50, 40, "GS119")]
    [InlineData(Gs1Target.Code128, Gs1Profile.GeneralDistribution, 160, 40, "GS119")]
    [InlineData(Gs1Target.DataMatrix, Gs1Profile.GeneralDistribution, 15, 15, null)]
    [InlineData(Gs1Target.DataMatrix, Gs1Profile.GeneralDistribution, 10, 10, "GS121")]
    [InlineData(Gs1Target.DataMatrix, Gs1Profile.RetailPointOfSale, 10, 10, null)]
    [InlineData(Gs1Target.DataMatrix, Gs1Profile.RetailPointOfSale, 15, 15, "GS120")]
    public void CheckPrint_RotatedSymbol_UsesPhysicalDimensions(Gs1Target target, Gs1Profile profile,
        double width, double height, string? expected)
    {
        var data = Gs1Validator.Parse(Product, target, profile);
        var result = Gs1Encoder.Encode(data, new() { Shape = DataMatrixShape.Square });
        foreach (int dpi in new[] { 203, 300, 600 })
        {
            var analysis = BarcodePrintAnalysis.Measure(result.Geometry!, result.Family!.Value, height, width, dpi, 90);
            Assert.Equal(expected, Gs1Encoder.CheckPrint(data, analysis, 90)?.Code);
        }
    }

    [Fact]
    public void Encode_InvalidOrDigitalLinkData_ProducesNoSymbol()
    {
        Assert.Equal("GS110", Gs1Encoder.Encode(Gs1Validator.Parse("(01)09520123456789")).ErrorCode);
        Assert.Equal("GS112", Gs1Encoder.Encode(Gs1Validator.Parse(Product, Gs1Target.DigitalLinkQr)).ErrorCode);
    }
}
