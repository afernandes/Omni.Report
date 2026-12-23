using Xunit;

namespace Reporting.Barcode.Tests;

public sealed class DataMatrixEncoderTests
{
    [Theory]
    [InlineData("123456", 12, 12)]
    [InlineData("ABC", 12, 12)]
    [InlineData("ABCD", 14, 14)]
    [InlineData("ABCDEFGHI", 34, 10)]
    public void Encode_AutomaticSize_UsesSmallestFittingCapacity(string text, int width, int height)
    {
        var symbol = DataMatrixEncoder.Encode(text);
        Assert.Equal(width, symbol.ViewBoxWidth);
        Assert.Equal(height, symbol.ViewBoxHeight);
        Assert.All(symbol.Bars, bar =>
        {
            Assert.InRange(bar.X, 1, width - 2);
            Assert.InRange(bar.X + bar.Width, 2, width - 1);
            Assert.InRange(bar.Y, 1, height - 2);
        });
    }

    [Fact]
    public void Encode_ShortValue_MatchesDecodedReferenceGrid()
    {
        var symbol = DataMatrixEncoder.Encode("A12");
        var rows = Enumerable.Range(0, 10).Select(_ => "..........".ToCharArray()).ToArray();
        foreach (var bar in symbol.Bars)
        {
            Array.Fill(rows[(int)bar.Y - 1], '#', (int)bar.X - 1, (int)bar.Width);
        }
        string[] expected =
        [
            "#.#.#.#.#.", "##...##.##", "#..#.#.#..", "###.##..##", "#.##.##...",
            "#.#.....##", "##..####..", "##.#.#####", "##....#.#.", "##########"
        ];
        Assert.Equal(expected, rows.Select(row => new string(row)));
    }

    [Fact]
    public void Encode_InvalidOptionsOrContent_RejectsWithoutReplacingCharacters()
    {
        Assert.Throws<ArgumentException>(() => DataMatrixEncoder.Encode("漢", new() { TextEncoding = DataMatrixTextEncoding.Latin1 }));
        Assert.Throws<ArgumentException>(() => DataMatrixEncoder.Encode("á", new() { TextEncoding = DataMatrixTextEncoding.Ascii }));
        Assert.Throws<ArgumentException>(() => DataMatrixEncoder.Encode("A", new() { Columns = 18 }));
        Assert.Throws<ArgumentException>(() => DataMatrixEncoder.Encode("A", new() { Rows = 9, Columns = 9 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => DataMatrixEncoder.Encode("A", new() { QuietZoneModules = 0 }));
        Assert.Throws<BarcodeCapacityException>(() => DataMatrixEncoder.Encode(new string('A', 50), new() { Shape = DataMatrixShape.Rectangle }));
        Assert.Throws<BarcodeCapacityException>(() => DataMatrixEncoder.Encode(new string('9', 3117)));
        Assert.Throws<BarcodeCapacityException>(() => DataMatrixEncoder.EncodeBytes(new byte[1557]));
        Assert.Throws<ArgumentException>(() => DataMatrixEncoder.EncodeBytes([]));
    }

    [Fact]
    public void Encode_ClassicSizesAndPayloads_ProduceIndependentReaderFixtures()
    {
        int[] sides = [10, 12, 14, 16, 18, 20, 22, 24, 26, 32, 36, 40, 44, 48, 52, 64, 72, 80, 88, 96, 104, 120, 132, 144];
        (int, int)[] rectangles = [(18, 8), (32, 8), (26, 12), (36, 12), (36, 16), (48, 16)];
        foreach (var (width, height) in sides.Select(side => (side, side)).Concat(rectangles))
        {
            var symbol = DataMatrixEncoder.Encode("A12", new() { Columns = width, Rows = height, QuietZoneModules = 2 });
            Assert.Equal(width + 4, symbol.ViewBoxWidth);
            Assert.Equal(height + 4, symbol.ViewBoxHeight);
            Verify($"{width}x{height}", symbol);
        }
        Verify("utf8", DataMatrixEncoder.Encode("Café 東京"));
        Verify("latin1", DataMatrixEncoder.Encode("Ação", new() { TextEncoding = DataMatrixTextEncoding.Latin1 }));
        Verify("digits", DataMatrixEncoder.Encode(new string('7', 3116)));
        foreach (int count in new[] { 1, 249, 250, 1555, 1556 })
        {
            Verify($"binary-{count}", DataMatrixEncoder.EncodeBytes(Enumerable.Range(0, count).Select(i => (byte)i).ToArray()));
        }
    }

    private static void Verify(string name, BarcodeGeometry symbol)
    {
        int width = (int)symbol.ViewBoxWidth;
        int height = (int)symbol.ViewBoxHeight;
        var pixels = Enumerable.Repeat((byte)255, width * height).ToArray();
        foreach (var bar in symbol.Bars)
        {
            Assert.Equal(1, bar.Height);
            Array.Fill(pixels, (byte)0, (int)bar.Y * width + (int)bar.X, (int)bar.Width);
        }
        Assert.Contains((byte)0, pixels);
        if (Environment.GetEnvironmentVariable("OMNIREPORT_DATAMATRIX_DIR") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        using var file = File.Create(Path.Combine(directory, name + ".pgm"));
        file.Write(System.Text.Encoding.ASCII.GetBytes($"P5\n{width} {height}\n255\n"));
        file.Write(pixels);
    }
}
