using Xunit;

namespace Reporting.Barcode.Tests;

public sealed class BarcodePrintAnalysisTests
{
    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(90, 0.5)]
    [InlineData(180, 1.0)]
    [InlineData(270, 0.5)]
    public void Measure_RectangularMatrix_UsesLocalAxes(int angle, double pitch)
    {
        var symbol = DataMatrixEncoder.Encode("A12", new() { Columns = 18, Rows = 8 });
        var analysis = BarcodePrintAnalysis.Measure(symbol, BarcodeFamily.Matrix, 20, 10, 203, angle);
        Assert.Equal(pitch, analysis.ModuleMillimeters, 6);
        Assert.Equal(203 * pitch / 25.4, analysis.DotsPerModule, 6);
        Assert.Equal(1, analysis.QuietZoneModules);
        Assert.Equal(angle is 90 or 270, analysis.HasUnusedSpace);
        Assert.False(analysis.LowResolution);
    }

    [Fact]
    public void Measure_SmallSymbol_WarnsAtLowResolutionOnly()
    {
        var symbol = DataMatrixEncoder.Encode("A12");
        Assert.True(BarcodePrintAnalysis.Measure(symbol, BarcodeFamily.Matrix, 2.4, 2.4, 203).LowResolution);
        Assert.False(BarcodePrintAnalysis.Measure(symbol, BarcodeFamily.Matrix, 2.4, 2.4, 300).LowResolution);
        Assert.Equal(2, symbol.DataCodewords);
        Assert.Equal(3, symbol.Capacity);
        Assert.Equal(30, DataMatrixSize.All.Count);
        Assert.Equal(6, DataMatrixSize.All.Count(s => s.Shape == DataMatrixShape.Rectangle));
    }

    [Fact]
    public void Measure_QrAndLinearSymbols_UsesEncodedQuietZones()
    {
        var qr = QrEncoder.ToGeometry(QrEncoder.EncodeUtf8("A12"));
        Assert.Equal(4, BarcodePrintAnalysis.Measure(qr, BarcodeFamily.Matrix, 20, 20, 600).QuietZoneModules);
        var linear = Barcode1DEncoder.Encode(BarcodeSymbology.Code128, "A12");
        var info = BarcodePrintAnalysis.Measure(linear, BarcodeFamily.Linear, 50, 5, 300);
        Assert.Equal(50 / linear.ViewBoxWidth, info.ModuleMillimeters);
        Assert.False(info.HasUnusedSpace);
        Assert.Throws<ArgumentOutOfRangeException>(() => BarcodePrintAnalysis.Measure(qr, BarcodeFamily.Matrix, 10, 20, 0));
    }
}
