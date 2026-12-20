using Reporting.Bands;
using Reporting.Common;
using Reporting.Paper;
using Reporting.Styling;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class WatermarkFormatTests
{
    [Theory]
    [InlineData("omni")]
    [InlineData("package")]
    [InlineData("xml")]
    [InlineData("json")]
    public void Save_DynamicWatermarks_RestoresPolicyAndEmbeddedResources(string format)
    {
        IReportSerializer serializer = format switch
        {
            "omni" => new OmniJsonSerializer(),
            "package" => new OmniPackageSerializer(),
            "xml" => new RepxSerializer(),
            _ => new RepJsonSerializer()
        };
        var report = new ReportDefinition("Invoice", PageSetup.A4Portrait, DetailBand.Empty)
        {
            Groups = EquatableArray.Create(new GroupBand("Store", "'Main'")),
            Watermarks = new WatermarkPolicy
            {
                Marks = EquatableArray.Create(new NamedWatermark("Company", new PageWatermark
                {
                    Text = new WatermarkText("A & B")
                })
                {
                    EnabledExpression = "Page.Number > 0",
                    TextExpression = "IIf(Page.Number < 3, 'A', 'B')",
                    ImageKeyExpression = "'Logo'"
                }),
                DefaultName = "Company",
                Images = EquatableDictionary<string, WatermarkImage>.Empty.SetItem("Logo",
                    new WatermarkImage(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII="))),
                Groups = EquatableDictionary<string, string>.Empty.SetItem("Store", "Company"),
                Rules = EquatableArray.Create(new WatermarkRule(WatermarkPages.Last, null),
                    new WatermarkRule(new WatermarkPages("1,3-5"), "Company", "Page.Number > 1"))
            }
        };
        var restored = serializer.LoadFromBytes(serializer.SaveToBytes(report));
        Assert.Equal(report, restored);
        Assert.True(restored.Watermarks!.Rules[1].Pages.Matches(4));
    }

    [Fact]
    public void Save_RulesOnlyInStrictRdl_RejectsLossBeforeWriting()
    {
        var report = new ReportDefinition("Invoice", PageSetup.A4Portrait, DetailBand.Empty)
        {
            Watermarks = new WatermarkPolicy
            {
                Marks = EquatableArray.Create(new NamedWatermark("Draft", new PageWatermark { Text = new WatermarkText("DRAFT") })),
                DefaultName = "Draft"
            }
        };
        var exporter = new RdlExporter { StrictMode = true };
        using var output = new MemoryStream();
        Assert.Throws<RdlMigrationException>(() => exporter.Save(report, output));
        Assert.Contains(exporter.Warnings, message => message.Contains("RDL_WATERMARK", StringComparison.Ordinal));
        Assert.Equal(0, output.Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_CombinedWatermark_RestoresAllSettings(bool xml)
    {
        IReportSerializer serializer = xml ? new RepxSerializer() : new RepJsonSerializer();
        var mark = new PageWatermark
        {
            Enabled = false,
            Area = WatermarkArea.Content,
            Text = new WatermarkText("A & B <COPY>\nSecond line")
            {
                Font = new Font("Arial", 18.5, FontStyle.Bold | FontStyle.Italic),
                Color = Color.FromHex("#6A112233"),
                Opacity = 0.37,
                Angle = -18.5,
                Rotation = WatermarkRotation.Custom,
                Layer = WatermarkLayer.Foreground
            },
            Image = new WatermarkImage(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII="))
            {
                Enabled = false,
                Mode = WatermarkImageMode.Tile,
                Angle = 19,
                Scale = 0.75,
                Opacity = 1,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom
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
