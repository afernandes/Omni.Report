using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class DataMatrixAuthoringTests
{
    private static Report Create() => ReportBuilder.Create("Labels")
        .Detail(d => d.Height(40)
            .DataMatrix("Fields.Code", BarcodeMatrixShape.Rectangle, 32, 8, 2, BarcodeTextEncoding.Latin1)
            .Bounds(2, 3, 30, 20).Angle(90).Bind("MatrixColumns", "Fields.Columns"))
        .Build();

    [Fact]
    public async Task TestBarcodeAsync_SelectedOccurrence_ResolvesBindingsWithoutChangingDefinition()
    {
        var report = ReportBuilder.Create("Inventory")
            .DataSource("Items", new[] { new { Code = "0012", Turn = 0 }, new { Code = "0034", Turn = 90 } })
            .DetailDataSet("Items")
            .Detail(d => d.Height(25).DataMatrix("Fields.Code").Bounds(0, 0, 40, 20).Bind("Angle", "Fields.Turn"))
            .Build();
        var request = new Layout.PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        var original = Assert.IsType<BarcodeElement>(Assert.Single(report.Definition.Detail.Elements));
        var result = await new Layout.ReportPaginator().TestBarcodeAsync(request, original.Id, 1);
        Assert.Equal(2, result.Records.Count);
        Assert.Equal("0034", result.Value);
        Assert.Equal(90, result.Barcode!.Angle);
        Assert.Equal(0, original.Angle);
        var encoded = Layout.BarcodeInspector.Encode(result.Barcode, result.Value!);
        Assert.Equal(2, encoded.Geometry!.DataCodewords);
    }

    [Fact]
    public void Save_ConfiguredMatrix_RestoresSettingsAndBinding()
    {
        IReportSerializer[] formats = [new RepJsonSerializer(), new RepxSerializer(), new OmniJsonSerializer(),
            new OmniPackageSerializer(), new RdlExporter()];
        foreach (var format in formats)
        {
            var definition = Create().Definition;
            var restored = format.LoadFromBytes(format.SaveToBytes(definition));
            // The RDL importer maps free Body items to the one-time report header.
            var items = format is RdlExporter ? restored.ReportHeader!.Elements : restored.Detail.Elements;
            var code = Assert.IsType<BarcodeElement>(Assert.Single(items));
            Assert.Equal(BarcodeSymbology.DataMatrix, code.Symbology);
            Assert.Equal("Fields.Code", code.Expression);
            Assert.Equal(BarcodeMatrixShape.Rectangle, code.MatrixShape);
            Assert.Equal(32, code.MatrixColumns);
            Assert.Equal(8, code.MatrixRows);
            Assert.Equal(2, code.QuietZoneModules);
            Assert.Equal(BarcodeTextEncoding.Latin1, code.TextEncoding);
            Assert.Equal(90, code.Angle);
            Assert.Equal("Fields.Columns", code.PropertyExpressions["MatrixColumns"]);
        }
    }

    [Fact]
    public void Save_RepeatingMatrix_RestoresRdlDetailScopeAndWarnsAboutExternalReaders()
    {
        var report = ReportBuilder.Create("Labels")
            .DataSource("Labels", new[] { new { Code = "0012" } }).DetailDataSet("Labels")
            .Detail(d => d.Height(20).DataMatrix("Fields.Code", BarcodeMatrixShape.Rectangle)
                .Bounds(0, 0, 40, 20).Bind("Angle", "90"))
            .Build();
        var exporter = new RdlExporter();
        var bytes = exporter.SaveToBytes(report.Definition);
        Assert.Contains(exporter.Warnings, w => w.StartsWith("RDL_DATAMATRIX", StringComparison.Ordinal));
        var restored = exporter.LoadFromBytes(bytes);
        Assert.Equal("Labels", restored.Detail.DataSetName);
        var code = Assert.IsType<BarcodeElement>(Assert.Single(restored.Detail.Elements));
        Assert.Equal(BarcodeSymbology.DataMatrix, code.Symbology);
        Assert.Equal("Fields.Code", code.Expression);
        Assert.Equal("90", code.PropertyExpressions["Angle"]);
    }

    [Fact]
    public void Save_StrictRdl_RejectsTextFallbackBeforeWriting()
    {
        using var stream = new MemoryStream();
        var exporter = new RdlExporter { StrictMode = true };
        Assert.Throws<RdlMigrationException>(() => exporter.Save(Create().Definition, stream));
        Assert.Contains(exporter.Warnings, w => w.StartsWith("RDL_DATAMATRIX", StringComparison.Ordinal));
        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public async Task PaginateAsync_BoundSettings_RejectsOnlyInvalidRecords()
    {
        var report = ReportBuilder.Create("Labels")
            .DataSource("Labels", new[] { new { Width = 19 }, new { Width = 18 }, new { Width = 32 } })
            .DetailDataSet("Labels")
            .Detail(d => d.Height(30).Barcode("'A12'").Bounds(0, 0, 40, 20)
                .Bind("Symbology", "'DataMatrix'").Bind("MatrixShape", "'Rectangle'")
                .Bind("MatrixColumns", "Fields.Width").Bind("MatrixRows", "8")
                .Bind("QuietZoneModules", "2").Bind("TextEncoding", "'Ascii'"))
            .Build();
        var output = await report.PaginateAsync();
        Assert.Single(output.Diagnostics, w => w.Code == "BAR002");
        var expected = new[] { 18, 32 }.Sum(columns =>
            Barcode.DataMatrixEncoder.Encode("A12", new() { Columns = columns, Rows = 8 }).Bars.Count);
        Assert.Equal(expected, output.Pages.SelectMany(p => p.Primitives).OfType<DrawRectanglePrimitive>().Count());
    }
}
