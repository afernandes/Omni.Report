using Reporting.Bands;
using Reporting.Paper;
using Reporting.Styling;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class WatermarkFormatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_CombinedWatermark_RestoresAllSettings(bool xml)
    {
        IReportSerializer serializer = xml ? new RepxSerializer() : new RepJsonSerializer();
        var mark = new PageWatermark
        {
            Enabled = false, Area = WatermarkArea.Content,
            Text = new WatermarkText("A & B <COPY>\nSecond line")
            {
                Font = new Font("Arial", 18.5, FontStyle.Bold | FontStyle.Italic), Color = Color.FromHex("#6A112233"),
                Opacity = 0.37, Angle = -18.5, Rotation = WatermarkRotation.Custom, Layer = WatermarkLayer.Foreground
            },
            Image = new WatermarkImage(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII="))
            {
                Enabled = false, Mode = WatermarkImageMode.Tile, Angle = 19, Scale = 0.75, Opacity = 1,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom
            }
        };
        var report = new ReportDefinition("Invoice", PageSetup.A4Portrait with { Watermark = mark }, DetailBand.Empty);
        Assert.Equal(report, serializer.LoadFromBytes(serializer.SaveToBytes(report)));
        var legacy = report with { PageSetup = PageSetup.A4Portrait };
        var bytes = serializer.SaveToBytes(legacy);
        Assert.DoesNotContain("watermark", System.Text.Encoding.UTF8.GetString(bytes), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(legacy, serializer.LoadFromBytes(bytes));
    }

    [Fact]
    public void Save_StrictRdlWithWatermark_ReportsLossBeforeWriting()
    {
        var report = new ReportDefinition("Invoice", PageSetup.A4Portrait with
        {
            Watermark = new PageWatermark { Text = new WatermarkText("DRAFT") }
        }, DetailBand.Empty);
        var exporter = new RdlExporter { StrictMode = true };
        using var output = new MemoryStream();
        Assert.Throws<RdlMigrationException>(() => exporter.Save(report, output));
        Assert.Contains(exporter.Warnings, message => message.Contains("RDL_WATERMARK", StringComparison.Ordinal));
        Assert.Equal(0, output.Length);
    }
}
