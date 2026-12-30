using System.Text;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using SkiaSharp;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class PdfImageOptionsTests
{
    [Theory]
    [InlineData(0, null)]
    [InlineData(101, null)]
    [InlineData(90, 0)]
    [InlineData(90, -1)]
    public void Constructor_InvalidImagePolicy_RejectsOptions(int quality, int? dpi)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SkiaPdfExporter(new() { ImageQuality = quality, MaxImageDpi = dpi }));
    }

    [Fact]
    public void Export_OpaquePng_UsesJpegOnlyWhenRequested()
    {
        var report = Record(SKEncodedImageFormat.Png);
        byte[] Export(bool enabled, int quality) => new SkiaPdfExporter(new()
        {
            CompressImages = enabled,
            ImageQuality = quality,
            CreationDate = DateTime.UnixEpoch
        }).ExportToBytes(report);

        var original = Export(false, 90);
        var high = Export(true, 90);
        var low = Export(true, 40);
        Assert.DoesNotContain("DCTDecode", Encoding.ASCII.GetString(original));
        Assert.Contains("DCTDecode", Encoding.ASCII.GetString(high));
        Assert.True(low.Length < high.Length && high.Length < original.Length);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png, false)]
    [InlineData(SKEncodedImageFormat.Png, true)]
    [InlineData(SKEncodedImageFormat.Jpeg, false)]
    public async Task ExportAsync_RecordedImage_PreservesResolutionPolicyAcrossPaths(SKEncodedImageFormat format, bool alpha)
    {
        var report = Record(format, alpha);
        using var file = new MemoryStream();
        RenderedReportFile.Save(report, file);
        file.Position = 0;
        using var source = RenderedReportFile.OpenPackage(file);
        var exporter = new SkiaPdfExporter(new()
        {
            CompressImages = true,
            MaxImageDpi = 100,
            CreationDate = DateTime.UnixEpoch
        });
        using var output = new MemoryStream();
        await exporter.ExportAsync(source, output);
        Assert.Equal(exporter.ExportToBytes(report), output.ToArray());
        using var pdf = PdfDocument.Open(output.ToArray());
        var image = Assert.Single(pdf.GetPage(1).GetImages());
        Assert.Equal(100, image.WidthInSamples);
        Assert.Equal(50, image.HeightInSamples);
        Assert.Equal(alpha, Encoding.ASCII.GetString(output.ToArray()).Contains("/SMask", StringComparison.Ordinal));
        using var original = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(report));
        Assert.Equal(400, Assert.Single(original.GetPage(1).GetImages()).WidthInSamples);
    }

    [Fact]
    public void CreateCanvasContext_FileResolutionLimit_ResamplesDirectImages()
    {
        var report = Record(SKEncodedImageFormat.Png);
        using var output = new MemoryStream();
        using (var canvas = PdfExportOptions.Default.CreateCanvasContext(output, "Image",
            pdf => pdf.MaxImageDpi(100), leaveOpen: true))
        {
            RenderedReportPlayer.PlayPage(report.Pages[0], canvas);
        }

        using var document = PdfDocument.Open(output.ToArray());
        var image = Assert.Single(document.GetPage(1).GetImages());
        Assert.Equal(100, image.WidthInSamples);
        Assert.Equal(50, image.HeightInSamples);
    }

    [Theory]
    [InlineData(ImageSizing.Stretch, 90, 50, 100)]
    // The PDF embeds the central quarter of the 200 x 100 resampled bitmap.
    [InlineData(ImageSizing.Fill, 90, 50, 100)]
    [InlineData(ImageSizing.Native, 0, 400, 200)]
    public void Export_RotatedOrCroppedImage_UsesVisibleSourceFraction(ImageSizing sizing, int angle, int width, int height)
    {
        var report = Record(SKEncodedImageFormat.Png, sizing: sizing, angle: angle);
        var exporter = new SkiaPdfExporter(new() { MaxImageDpi = 100 });
        using var pdf = PdfDocument.Open(exporter.ExportToBytes(report));
        var image = Assert.Single(pdf.GetPage(1).GetImages());
        Assert.Equal(width, image.WidthInSamples);
        Assert.Equal(height, image.HeightInSamples);
    }

    private static RenderedReport Record(SKEncodedImageFormat format, bool alpha = false,
        ImageSizing sizing = ImageSizing.Stretch, int angle = 0)
    {
        using var bitmap = new SKBitmap(400, 200, SKColorType.Bgra8888, alpha ? SKAlphaType.Premul : SKAlphaType.Opaque);
        var random = new Random(42);
        bitmap.Pixels = Enumerable.Range(0, 80000).Select(i => new SKColor((byte)random.Next(256),
            (byte)(i % 256), (byte)(i / 400), (byte)(alpha ? 128 : 255))).ToArray();
        using var encoded = bitmap.Encode(format, 95);
        using var metrics = new SkiaRenderingContext(96);
        using var recorder = new RecordingRenderingContext(metrics);
        recorder.DrawPage(PageSetup.A4Portrait, page => page.Image(encoded.ToArray(), b => b.At(0, 0).Size(25.4, 12.7).Sizing(sizing).Angle(angle)));
        return recorder.ToRenderedReport();
    }
}
