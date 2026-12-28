using System.Security.Cryptography;
using Xunit;

namespace Reporting.Barcode.Tests;

public sealed class Pdf417EncoderTests
{
    [Fact]
    public void Encode_FixedGrid_AccountsForOverheadAndQuietZones()
    {
        var symbol = Pdf417Encoder.Encode("AB", new() { Columns = 4, Rows = 12 });
        var grid = Assert.IsType<Pdf417Dimensions>(symbol.Pdf417);
        Assert.Equal(141, symbol.ViewBoxWidth);
        Assert.Equal(40, symbol.ViewBoxHeight);
        Assert.Equal(1, grid.DataCodewords);
        Assert.Equal(39, grid.Capacity);
        Assert.Equal(38, grid.PaddingCodewords);
        Assert.Equal(8, grid.CorrectionCodewords);
        Assert.Equal(12 * (4 * 4 + 17), symbol.Bars.Count);
        Assert.All(symbol.Bars, bar =>
        {
            Assert.InRange(bar.X, 2, 139 - bar.Width);
            Assert.InRange(bar.Y, 2, 38 - bar.Height);
            Assert.Equal(3, bar.Height);
        });
        var analysis = BarcodePrintAnalysis.Measure(symbol, BarcodeFamily.Stacked, 141 * 25.4 / 75, 40 * 25.4 / 75, 300);
        Assert.Equal(4, analysis.DotsPerModule, 6);
        Assert.Equal(2, analysis.MinimumQuietZoneModules);
        Assert.False(analysis.LowMargin);
    }

    [Theory]
    [InlineData(40, 2)]
    [InlineData(41, 3)]
    [InlineData(160, 3)]
    [InlineData(161, 4)]
    [InlineData(320, 4)]
    [InlineData(321, 5)]
    [InlineData(863, 5)]
    public void Encode_AutomaticCorrection_UsesPayloadThresholds(int count, int level)
    {
        var symbol = Pdf417Encoder.Encode(new string('A', count * 2));
        Assert.Equal(count, symbol.DataCodewords);
        Assert.Equal(level, (int)symbol.Pdf417!.ErrorCorrection);
    }

    [Fact]
    public void Encode_ExplicitCorrection_DoesNotDowngradeOrTruncate()
    {
        var low = new Pdf417Options { ErrorCorrection = Pdf417ErrorCorrectionLevel.Level0 };
        Assert.Equal(925, Pdf417Encoder.Encode(new string('0', 2710), low).DataCodewords);
        Assert.Equal(925, Pdf417Encoder.Encode(new string('A', 1850), low).DataCodewords);
        Assert.Equal(925, Pdf417Encoder.EncodeBytes(new byte[1108], low).DataCodewords);
        Assert.Throws<BarcodeCapacityException>(() => Pdf417Encoder.Encode(new string('0', 2711), low));
        Assert.Throws<BarcodeCapacityException>(() => Pdf417Encoder.EncodeBytes(new byte[1109], low));
        Assert.Throws<BarcodeCapacityException>(() => Pdf417Encoder.Encode(new string('A', 1728)));
        Assert.Throws<BarcodeCapacityException>(() => Pdf417Encoder.Encode("A", new() { Columns = 1, Rows = 3 }));
        Assert.Throws<BarcodeCapacityException>(() => Pdf417Encoder.Encode("A",
            new() { Columns = 4, Rows = 12, ErrorCorrection = Pdf417ErrorCorrectionLevel.Level8 }));
    }

    [Fact]
    public void Encode_SizedBox_OptimizesModuleAndRespectsFixedAxes()
    {
        const string value = "SHIPMENT 1234567890 DOCK B";
        var options = new Pdf417Options().Fit(80, 18);
        var symbol = Pdf417Encoder.Encode(value, options);
        double scale = Math.Min(80 / symbol.ViewBoxWidth, 18 / symbol.ViewBoxHeight);
        int min = symbol.DataCodewords!.Value + 9;
        for (int columns = 1; columns <= 30; columns++)
        {
            for (int rows = 3; rows <= 90; rows++)
            {
                if (columns * rows < min || columns * rows > 928) continue;
                Assert.True(scale >= Math.Min(80d / (17 * columns + 73), 18d / (3 * rows + 4)));
            }
        }
        Assert.Equal(symbol.Pdf417, Pdf417Encoder.Encode(value, options.Fit(18, 80, 90)).Pdf417);
        Assert.Equal(5, Pdf417Encoder.Encode(value, options with { Columns = 5 }).Pdf417!.Columns);
        Assert.Equal(12, Pdf417Encoder.Encode(value, options with { Rows = 12 }).Pdf417!.Rows);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(31, 3)]
    [InlineData(1, 2)]
    [InlineData(1, 91)]
    [InlineData(30, 31)]
    public void Encode_InvalidGrid_RejectsDimensions(int columns, int rows)
    {
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("AB", new() { Columns = columns, Rows = rows }));
    }

    [Fact]
    public void Encode_IncompatibleSettings_RejectsLossyConversions()
    {
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("A", new() { QuietZoneModules = 1 }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("A", new() { RowHeight = 2 }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("A", new() { AspectRatio = double.NaN }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("A", new() { ErrorCorrection = (Pdf417ErrorCorrectionLevel)9 }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("A", new() { Compaction = (Pdf417Compaction)9 }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("é", new() { TextEncoding = Pdf417TextEncoding.Ascii }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("東京", new() { TextEncoding = Pdf417TextEncoding.Latin1 }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("\ud800"));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.Encode("é", new() { Compaction = Pdf417Compaction.Text }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.EncodeBytes([1], new() { Compaction = Pdf417Compaction.Numeric }));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.EncodeBase64("AB=="));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.EncodeBase64("AA==\n"));
        Assert.ThrowsAny<ArgumentException>(() => Pdf417Encoder.EncodeBase64("invalid"));
        Assert.ThrowsAny<ArgumentException>(() => new Pdf417Options().Fit(5, 10, 45));
        Assert.ThrowsAny<ArgumentException>(() => new Pdf417Options().Fit(0, 10));
    }

    [Fact]
    public void Encode_RegisteredEncoder_MatchesDirectApiAndProtectsPayload()
    {
        var registry = BarcodeEncoderRegistry.Default;
        var registered = registry.Encode("PDF417", "ABC");
        Assert.Equal(BarcodeFamily.Stacked, registered.Family);
        Assert.Equal(Pdf417Encoder.Encode("ABC").NormalizedBars(), registered.Geometry!.NormalizedBars());
        Assert.Equal("BAR001", registry.Encode("PDF417", "").ErrorCode);
        Assert.Equal("BAR003", registry.Encode("PDF417", new string('A', 2000)).ErrorCode);
        var numeric = registry.With(new Pdf417BarcodeEncoder(new() { Compaction = Pdf417Compaction.Numeric }));
        var invalid = numeric.Encode("PDF417", "123private");
        Assert.Equal("BAR002", invalid.ErrorCode);
        Assert.DoesNotContain("private", invalid.ErrorMessage);
        Assert.Equal(Pdf417Encoder.EncodeBytes([0, 255, 1]).NormalizedBars(),
            Pdf417Encoder.EncodeBase64("AP8B").NormalizedBars());
    }

    // pdf417gen 0.8.1 reference: AB = word 1, padded to the fixed grid.
    // Hash one ASCII bit per module, excluding quiet zones and duplicate scanlines.
    [Theory]
    [InlineData(0, 4, 12, "A87C028148CF71503AB8425F12882823E6CFC9529E946CCBED2BF3A5A75E1716")]
    [InlineData(1, 4, 12, "FEFC28C25A73788616FC71C2713FD709E0896430631C3B468D3B4F3B9FC16468")]
    [InlineData(2, 4, 12, "C93E6E13C4E867819FEA6C29DA2611B8F6F0442B84E3EBE11F7C6CDBCFB20FBD")]
    [InlineData(3, 4, 12, "BA54DC48C9AA37BA37BCA6FB96B0D9C49690650CB1DC31C2C883F6A277111F7C")]
    [InlineData(4, 4, 12, "70987FD845F5CC87D4218975F5618D2E1EA0FBB8C0F116FF9829D6C34CE9498F")]
    [InlineData(5, 10, 55, "7EAACC20AD68ADF4E6F94991F2F00B910E5AECC57B6C131CDAAD25C05A30CAD6")]
    [InlineData(6, 10, 55, "E5F03049F43DAFAEE7BFE4B29611AA634B7FC80E267440148258758261E6CE45")]
    [InlineData(7, 10, 55, "57ED69F1C790BD256848587ADF09CE7643706641D4D93E6D0EFDC7E8A0FB0C5E")]
    [InlineData(8, 10, 55, "99B7AABDD0BF4ACA1ADC9354B23B7E1275749FE6C0B8404220EAF845A6CCF4A0")]
    public void Encode_FixedCorrection_MatchesIndependentReference(int level, int columns, int rows, string expected)
    {
        var symbol = Pdf417Encoder.Encode("AB", new()
        {
            Columns = columns,
            Rows = rows,
            ErrorCorrection = (Pdf417ErrorCorrectionLevel)level
        });
        int width = (int)symbol.ViewBoxWidth - 4;
        var modules = Enumerable.Repeat((byte)'0', width * rows).ToArray();
        foreach (var bar in symbol.Bars)
        {
            int row = ((int)bar.Y - 2) / 3;
            Array.Fill(modules, (byte)'1', row * width + (int)bar.X - 2, (int)bar.Width);
        }
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(modules)));
    }
}
