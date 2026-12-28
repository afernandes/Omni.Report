using System.Text;
using Xunit;

namespace Reporting.Barcode.Tests;

public sealed class Pdf417ReadingTests
{
    [Fact]
    public void Encode_ReferencePayloads_ProducesReadableFullSymbols()
    {
        const string shipment = "SHIP-0001 / Dock 42";
        for (int level = 0; level <= 8; level++)
        {
            var symbol = Pdf417Encoder.Encode(shipment, new() { ErrorCorrection = (Pdf417ErrorCorrectionLevel)level });
            Assert.Equal(2 << level, symbol.Pdf417!.CorrectionCodewords);
            Write($"level-{level}", symbol);
        }
        Write("transition", Pdf417Encoder.Encode("aBCD zYz A1b2 .1-A A"));
        Write("fallback", Pdf417Encoder.Encode(string.Concat(Enumerable.Repeat("a1", 500)),
            new() { ErrorCorrection = Pdf417ErrorCorrectionLevel.Level0 }));
        Write("fixed", Pdf417Encoder.Encode("AB", new() { Columns = 4, Rows = 12 }));
        Write("mixed", Pdf417Encoder.Encode("HELLOé12345678901234567890Mixed 中文 00001"));
        Write("latin", Pdf417Encoder.Encode("Café", new() { TextEncoding = Pdf417TextEncoding.Latin1 }));
        Write("utf8", Pdf417Encoder.Encode("São Paulo 東京 🚚", new() { Compaction = Pdf417Compaction.Byte }));
        Write("ascii", Pdf417Encoder.Encode(string.Concat(Enumerable.Range(32, 95).Select(i => (char)i)) + "\r\n\t",
            new() { Compaction = Pdf417Compaction.Text, TextEncoding = Pdf417TextEncoding.Ascii }));
        Write("base64", Pdf417Encoder.EncodeBase64("AP8B"));
        foreach (int length in new[] { 1, 5, 6, 7, 11, 12, 13, 256 })
        {
            Write($"bytes-{length}", Pdf417Encoder.EncodeBytes(Enumerable.Range(0, length).Select(i => (byte)i).ToArray()));
        }
        foreach (int length in new[] { 1, 13, 43, 44, 45, 88, 89 })
        {
            Write($"digits-{length}", Pdf417Encoder.Encode(new string('0', length - 1) + "7",
                new() { Compaction = Pdf417Compaction.Numeric }));
        }
    }

    private static void Write(string name, BarcodeGeometry symbol)
    {
        Assert.NotEmpty(symbol.Bars);
        if (Environment.GetEnvironmentVariable("OMNIREPORT_PDF417_DIR") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        const int scale = 3;
        int width = (int)symbol.ViewBoxWidth * scale;
        int height = (int)symbol.ViewBoxHeight * scale;
        var pixels = Enumerable.Repeat((byte)255, width * height).ToArray();
        foreach (var bar in symbol.Bars)
        {
            for (int y = (int)bar.Y * scale; y < (bar.Y + bar.Height) * scale; y++)
                Array.Fill(pixels, (byte)0, y * width + (int)bar.X * scale, (int)bar.Width * scale);
        }
        using var file = File.Create(Path.Combine(directory, name + ".pgm"));
        file.Write(Encoding.ASCII.GetBytes($"P5\n{width} {height}\n255\n"));
        file.Write(pixels);
    }
}
