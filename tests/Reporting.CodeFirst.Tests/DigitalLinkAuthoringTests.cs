using Reporting.Barcode.Gs1;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class DigitalLinkAuthoringTests
{
    private static Report Create(BarcodeSymbology carrier) => ReportBuilder.Create("Products")
        .UseDigitalLink("https://example.org")
        .Detail(d => d.Height(50).DigitalLink(fields => fields.Value("01", "09520123456788")
            .Bind("10", "Parameters.Lot"), carrier, correction: QrEccLevel.High)
            .Bounds(0, 0, 40, 40)).Build();

    [Theory]
    [InlineData(BarcodeSymbology.QrCode)]
    [InlineData(BarcodeSymbology.DataMatrix)]
    public void Save_DigitalLink_RestoresBindingsWithoutResolver(BarcodeSymbology carrier)
    {
        var report = Create(carrier);
        var expected = Assert.IsType<BarcodeElement>(Assert.Single(report.Definition.Detail.Elements));
        IReportSerializer[] formats = [new RepJsonSerializer(), new RepxSerializer(), new OmniJsonSerializer(),
            new OmniPackageSerializer(), new RdlExporter()];
        foreach (var format in formats)
        {
            var bytes = format.SaveToBytes(report.Definition);
            Assert.DoesNotContain("example.org", System.Text.Encoding.UTF8.GetString(bytes));
            var restored = format.LoadFromBytes(bytes);
            var code = Assert.IsType<BarcodeElement>(Assert.Single(restored.ReportHeader?.Elements ?? restored.Detail.Elements));
            Assert.Equal(expected.Gs1, code.Gs1);
            Assert.Equal(carrier, code.Symbology);
            Assert.Equal(QrEccLevel.High, code.QrEcc);
            var data = BarcodeInspector.InspectGs1(code, _ => "ABC");
            Assert.Equal("GS112", BarcodeInspector.EncodeGs1(code, data).ErrorCode);
            Assert.Equal("https://other.example/01/09520123456788/10/ABC",
                BarcodeInspector.EncodeGs1(code, data, new Gs1DigitalLink("https://other.example")).DigitalLinkUri);
        }
        using var stream = new MemoryStream();
        var exporter = new RdlExporter { StrictMode = true };
        Assert.Throws<RdlMigrationException>(() => exporter.Save(report.Definition, stream));
        Assert.Equal(0, stream.Length);
        Assert.Contains(exporter.Warnings, w => w.StartsWith("RDL_DIGITALLINK", StringComparison.Ordinal));
    }

    [Fact]
    public void DigitalLink_UnsupportedOrIncompleteDefinition_RejectsAuthoring()
    {
        Assert.Throws<InvalidOperationException>(() => ReportBuilder.Create("Missing")
            .Detail(d => d.DigitalLink(fields => fields.Value("10", "LOT"))).Build());
        Assert.Throws<ArgumentException>(() => Create(BarcodeSymbology.Code128));
        Assert.Throws<ArgumentException>(() => ReportBuilder.Create("Duplicate")
            .Detail(d => d.DigitalLink(fields => fields.Value("01", "09520123456788").Bind("01", "Fields.Code"))).Build());
    }
}
