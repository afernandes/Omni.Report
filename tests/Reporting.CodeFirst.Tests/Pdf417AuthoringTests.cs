using Reporting.Barcode;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class Pdf417AuthoringTests
{
    private static Report Shipments() => ReportBuilder.Create("Shipments")
        .DataSource("Shipments", new[] { new { Code = "00127", Columns = 4 }, new { Code = "00234", Columns = 5 } })
        .DetailDataSet("Shipments")
        .Detail(d => d.Height(48)
            .Pdf417("Fields.Code", o => o.Rows(12).Columns(3).RowHeight(4).QuietZoneModules(3)
                .Compaction(Pdf417Compaction.Numeric).TextEncoding(BarcodeTextEncoding.Ascii)
                .ErrorCorrection(Pdf417ErrorCorrectionLevel.Level0))
            .Bounds(2, 3, 80, 40).ShowText().Angle(90)
            .Bind("Pdf417Columns", "Fields.Columns"))
        .Build();

    [Fact]
    public void Save_RepeatingSymbol_RestoresAllOptionsAndBindings()
    {
        var report = Shipments();
        IReportSerializer[] serializers = [new OmniPackageSerializer(), new OmniJsonSerializer(),
            new RepxSerializer(), new RepJsonSerializer(), new RdlExporter()];
        foreach (var serializer in serializers)
        {
            var bytes = serializer.SaveToBytes(report.Definition);
            if (serializer is RdlExporter rdl)
            {
                Assert.Contains(rdl.Warnings, w => w.StartsWith("RDL_PDF417", StringComparison.Ordinal));
            }
            var restored = serializer.LoadFromBytes(bytes);
            Assert.Equal("Shipments", restored.Detail.DataSetName);
            var symbol = Assert.IsType<BarcodeElement>(Assert.Single(restored.Detail.Elements));
            Assert.Equal(Elements.BarcodeSymbology.Pdf417, symbol.Symbology);
            Assert.Equal("Fields.Code", symbol.Expression);
            Assert.Equal(90, symbol.Angle);
            Assert.True(symbol.ShowText);
            Assert.Equal(BarcodeCompaction.Numeric, symbol.Pdf417Compaction);
            Assert.Equal(3, symbol.Pdf417Columns);
            Assert.Equal(12, symbol.Pdf417Rows);
            Assert.Equal(4, symbol.Pdf417RowHeight);
            Assert.Equal(3, symbol.QuietZoneModules);
            Assert.Equal(0, symbol.Pdf417ErrorCorrection);
            Assert.Equal(BarcodeTextEncoding.Ascii, symbol.TextEncoding);
            Assert.Equal("Fields.Columns", symbol.PropertyExpressions["Pdf417Columns"]);
        }
    }

    [Fact]
    public void Save_StrictRdl_RejectsUnsupportedSymbolBeforeWriting()
    {
        using var stream = new MemoryStream();
        var exporter = new RdlExporter { StrictMode = true };
        Assert.Throws<RdlMigrationException>(() => exporter.Save(Shipments().Definition, stream));
        Assert.Empty(stream.ToArray());
        Assert.Contains(exporter.Warnings, w => w.StartsWith("RDL_PDF417", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TestBarcodeAsync_BoundGrade_MatchesRenderedRecords()
    {
        var report = Shipments();
        var element = Assert.IsType<BarcodeElement>(Assert.Single(report.Definition.Detail.Elements));
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        var test = await new ReportPaginator().TestBarcodeAsync(request, element.Id, 1);
        Assert.Equal("00234", test.Value);
        var resolved = Assert.IsType<BarcodeElement>(test.Barcode);
        Assert.Equal(5, BarcodeInspector.Encode(resolved, test.Value!).Geometry!.Pdf417!.Columns);
        Assert.Equal(3, element.Pdf417Columns);
        var output = await report.PaginateAsync();
        Assert.Empty(output.Diagnostics);
        var page = Assert.Single(output.Pages);
        Assert.Equal(["00127", "00234"], page.Primitives.OfType<DrawTextPrimitive>().Select(t => t.Text).ToArray());
        Assert.Equal(12 * (4 * 4 + 17 + 5 * 4 + 17), page.Primitives.OfType<DrawRectanglePrimitive>().Count());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(90, true)]
    [InlineData(180, true)]
    [InlineData(270, false)]
    public async Task PaginateAsync_AutomaticGrid_MatchesCanvasAndReopenedDocument(int angle, bool caption)
    {
        const string value = "Parcel 00123456789012345";
        var report = ReportBuilder.Create("Parcels")
            .Page(p => p.Margins(0))
            .Detail(d => d.Height(60).Pdf417($"'{value}'").Bounds(3, 4, 80, 42).Angle(angle).ShowText(caption))
            .Build();
        var output = await report.PaginateAsync();
        Assert.Empty(output.Diagnostics);
        var original = Assert.Single(output.Pages);
        using var metrics = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(metrics);
        recorder.DrawPage(report.Definition.PageSetup, page =>
        {
            page.Pdf417(value, box =>
            {
                box.At(3, 4).Size(80, 42).Angle(angle);
                if (caption) box.Caption(value);
            });
        });
        var canvas = Assert.Single(recorder.ToRenderedReport().Pages);
        Assert.NotEmpty(original.Primitives);
        Assert.Equal(Bars(original), Bars(canvas));
        Assert.Equal(caption ? 1 : 0, original.Primitives.OfType<DrawTextPrimitive>().Count());
        Assert.Equal(Text(original), Text(canvas));
        using var file = new MemoryStream();
        RenderedReportFile.Save(output, file);
        file.Position = 0;
        using var package = RenderedReportFile.OpenPackage(file, new() { MaxMaterializedBytes = 1 });
        Assert.Equal(original.Primitives, package.GetPage(0).Primitives);

        static IEnumerable<(string Text, Geometry.Rectangle Bounds, double Angle)> Text(RenderedPage page) =>
            page.Primitives.OfType<DrawTextPrimitive>().Select(p => (p.Text, p.Bounds, p.Style.Angle));
    }

    private static IEnumerable<Geometry.Rectangle> Bars(RenderedPage page) =>
        page.Primitives.OfType<DrawRectanglePrimitive>().Select(r => r.Bounds);

    [Fact]
    public async Task PaginateAsync_Base64_RendersOnlyOriginalBytes()
    {
        var report = ReportBuilder.Create("Binary").Page(p => p.Margins(0))
            .Detail(d => d.Height(40).Pdf417("'AP8B'", o => o.Base64()).ShowText().Bounds(2, 2, 80, 30)).Build();
        var output = await report.PaginateAsync();
        var original = Assert.Single(output.Pages);
        Assert.NotEmpty(Bars(original));
        Assert.Empty(original.Primitives.OfType<DrawTextPrimitive>());
        using var metrics = new SkiaRenderingContext();
        using var recorder = new RecordingRenderingContext(metrics);
        recorder.DrawPage(report.Definition.PageSetup, page =>
            page.Pdf417(new byte[] { 0, 255, 1 }, b => b.At(2, 2).Size(80, 30)));
        recorder.DrawPage(report.Definition.PageSetup, page =>
            page.Pdf417Base64("AP8B", b => b.At(2, 2).Size(80, 30)));
        Assert.All(recorder.ToRenderedReport().Pages, page => Assert.Equal(Bars(original), Bars(page)));
    }

    [Fact]
    public async Task StreamPagesAsync_LateInvalidRecord_ProtectsPayloadAndRejectsStrictStream()
    {
        var report = ReportBuilder.Create("Inventory")
            .DataSource("Items", new[] { new { Value = "0001" }, new { Value = "private" }, new { Value = "0003" } })
            .DetailDataSet("Items")
            .Detail(d => d.Height(170).Pdf417("Fields.Value").Bounds(0, 0, 80, 40)
                .Bind("Pdf417Compaction", "'Numeric'").Bind("Pdf417ErrorCorrection", "0")
                .Bind("Pdf417RowHeight", "4").Bind("Pdf417Rows", "12").Bind("Pdf417Columns", "4"))
            .Build();
        var output = await report.PaginateAsync();
        var diagnostic = Assert.Single(output.Diagnostics, d => d.Code == "BAR002");
        Assert.Contains("Occurrence 2", diagnostic.Message);
        Assert.DoesNotContain("private", diagnostic.Message);
        Assert.Equal(2 * 12 * 33, output.Pages.SelectMany(Bars).Count());
        var request = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            StrictBarcodes = true
        };
        await using var pages = new ReportPaginator().StreamPagesAsync(request).GetAsyncEnumerator();
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => pages.MoveNextAsync().AsTask());
        Assert.Contains("BAR002", error.Message);
        Assert.DoesNotContain("private", error.Message);
    }

    [Fact]
    public async Task PaginateAsync_LateCapacityFailure_ReportsOccurrenceAndContinues()
    {
        var report = ReportBuilder.Create("Parcels")
            .DataSource("Parcels", new[] { new { Code = "A" }, new { Code = new string('X', 200) }, new { Code = "B" } })
            .DetailDataSet("Parcels")
            .Detail(d => d.Height(42).Pdf417("Fields.Code", o => o.Columns(2).Rows(8)).Bounds(2, 2, 80, 30))
            .Build();
        var output = await report.PaginateAsync();
        var diagnostic = Assert.Single(output.Diagnostics, d => d.Code == "BAR003");
        Assert.Contains("Occurrence 2", diagnostic.Message);
        Assert.DoesNotContain("XXXXX", diagnostic.Message);
        Assert.Equal(2 * 8 * 25, output.Pages.SelectMany(Bars).Count());
    }
}
