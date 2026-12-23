using Xunit;

namespace Reporting.Barcode.Tests;

public sealed class BarcodeEncoderRegistryTests
{
    [Theory]
    [InlineData("Ean13", "590123412345")]
    [InlineData("Ean8", "1234567")]
    [InlineData("UpcA", "03600029145")]
    [InlineData("Code128", "ABC")]
    [InlineData("Code39", "ABC")]
    [InlineData("Codabar", "1234")]
    [InlineData("Itf", "1234")]
    [InlineData("Isbn", "0306406152")]
    [InlineData("Issn", "03178471")]
    public void Encode_LinearSymbol_PreservesExistingGeometry(string name, string value)
    {
        var expected = Barcode1DEncoder.Encode(Enum.Parse<BarcodeSymbology>(name), value);
        var result = BarcodeEncoderRegistry.Default.Encode(name, value);
        Assert.Equal(BarcodeFamily.Linear, result.Family);
        Assert.Equal(expected.NormalizedBars(), result.Geometry!.NormalizedBars());
        Assert.Equal(expected.Checksum, result.Geometry.Checksum);
    }

    [Theory]
    [InlineData("unknown", "secret", "BAR008")]
    [InlineData("DataMatrix", "", "BAR001")]
    [InlineData("Ean8", "secret", "BAR002")]
    public void Encode_InvalidRequest_ReturnsSafeDiagnostic(string name, string value, string code)
    {
        var result = BarcodeEncoderRegistry.Default.Encode(name, value);
        Assert.Null(result.Geometry);
        Assert.Equal(code, result.ErrorCode);
        Assert.DoesNotContain("secret", result.ErrorMessage);
    }

    [Fact]
    public void With_FixedSize_DoesNotModifyDefaultEncoders()
    {
        var registry = BarcodeEncoderRegistry.Default.With(new DataMatrixBarcodeEncoder(new() { Columns = 10, Rows = 10 }));
        Assert.Equal("BAR003", registry.Encode("datamatrix", "ABCD").ErrorCode);
        Assert.Equal(BarcodeFamily.Matrix, BarcodeEncoderRegistry.Default.Encode("DataMatrix", "ABCD").Family);
        Assert.Equal(QrEncoder.ToGeometry(QrEncoder.EncodeUtf8("ABC")).NormalizedBars(),
            registry.Encode("QrCode", "ABC").Geometry!.NormalizedBars());
    }
}
