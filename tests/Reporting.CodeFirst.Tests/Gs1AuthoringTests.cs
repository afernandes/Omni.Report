using Reporting.Elements;
using Reporting.Layout;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class Gs1AuthoringTests
{
    private static Report Create() => ReportBuilder.Create("Inventory")
        .DataSource("Items", new[] { new { Lot = "private value" }, new { Lot = "0007" } })
        .DetailDataSet("Items")
        .Detail(d => d.Height(25).DataMatrix("").Gs1(new Gs1Definition
        {
            Fields = new(new Gs1Field[] { new("01", "09520123456788"), new("10", "Fields.Lot", true) })
        }).Bounds(0, 0, 40, 20))
        .Build();

    [Fact]
    public async Task TestBarcodeAsync_InvalidThenValidRow_ReportsEachOccurrenceWithoutFallback()
    {
        var report = Create();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        var original = Assert.IsType<BarcodeElement>(Assert.Single(report.Definition.Detail.Elements));
        var paginator = new ReportPaginator();
        var invalid = await paginator.TestBarcodeAsync(request, original.Id);
        Assert.Equal("GS108", Assert.Single(invalid.Gs1!.Issues).Code);
        Assert.Equal(string.Empty, invalid.Value);
        var valid = await paginator.TestBarcodeAsync(request, original.Id, 1);
        Assert.Equal("(01)09520123456788(10)0007", valid.Value);
        Assert.NotNull(BarcodeInspector.Encode(original, valid.Value!).Geometry);
        var output = await paginator.PaginateAsync(request);
        Assert.Contains(output.Diagnostics, d => d.Code == "GS108" && d.Feature == original.Id &&
            d.Message.Contains("Occurrence 1") && d.Message.Contains("(10)") && !d.Message.Contains("private"));
        Assert.Single(output.Diagnostics, d => d.Feature == original.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StreamPagesWithDiagnosticsAsync_InvalidLabel_PublishesOnlyAfterCompletion(bool stopEarly)
    {
        var report = Create();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources };
        var completions = new List<IReadOnlyList<PaginationDiagnostic>>();
        await foreach (var page in new ReportPaginator().StreamPagesWithDiagnosticsAsync(request, completions.Add))
        {
            Assert.NotEmpty(page.Primitives);
            Assert.Empty(completions);
            if (stopEarly) break;
        }
        if (stopEarly) Assert.Empty(completions);
        else Assert.Contains(Assert.Single(completions), diagnostic => diagnostic.Code == "GS108");
    }

    [Fact]
    public async Task StreamPagesAsync_StrictValidation_FailsBeforeFirstPage()
    {
        var report = Create();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources, StrictBarcodes = true };
        await using var pages = new ReportPaginator().StreamPagesAsync(request).GetAsyncEnumerator();
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => pages.MoveNextAsync().AsTask());
        Assert.Contains("GS108", error.Message);
        Assert.DoesNotContain("private", error.Message);
    }

    [Fact]
    public async Task StreamPagesAsync_LateInvalidRecord_DoesNotReleaseEarlierPages()
    {
        var report = ReportBuilder.Create("Batch")
            .DataSource("Items", Enumerable.Range(1, 30).Select(i => new { Code = i == 30 ? "" : "123" }).ToArray())
            .DetailDataSet("Items")
            .Detail(d => d.Height(30).Barcode("Fields.Code").Bounds(0, 0, 40, 20))
            .Build();
        var request = new PaginationRequest { Definition = report.Definition, DataSources = report.DataSources, StrictBarcodes = true };
        await using var pages = new ReportPaginator().StreamPagesAsync(request).GetAsyncEnumerator();
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => pages.MoveNextAsync().AsTask());
        Assert.Contains("BAR001", error.Message);
    }

    [Fact]
    public void Gs1_UnsupportedCarrier_RejectsPlainFallback()
    {
        Assert.Throws<InvalidOperationException>(() => ReportBuilder.Create("Inventory")
            .Detail(d => d.Height(25).Barcode("", BarcodeSymbology.Code39).Gs1(new()))
            .Build());
    }

    [Fact]
    public void InspectGs1_BoundValue_DoesNotEvaluateReturnedText()
    {
        var code = Assert.IsType<BarcodeElement>(Assert.Single(Create().Definition.Detail.Elements));
        int calls = 0;
        var data = BarcodeInspector.InspectGs1(code, _ =>
        {
            calls++;
            return "Fields.Secret";
        });
        Assert.Equal(1, calls);
        Assert.Equal("(01)09520123456788(10)Fields.Secret", data.HumanReadable);
        var error = BarcodeInspector.InspectGs1(code, _ => throw new InvalidOperationException("private"));
        var issue = Assert.Single(error.Issues);
        Assert.Equal("GS114", issue.Code);
        Assert.Equal("10", issue.Ai);
        Assert.DoesNotContain("private", issue.Message);
    }

    [Fact]
    public async Task PaginateAsync_DistributionProfile_ExcludesCaptionFromBarHeight()
    {
        var report = ReportBuilder.Create("Pallet")
            .Detail(d => d.Height(50)
                .Barcode("(00)106141411234567897")
                .Gs1(new Gs1Definition { Profile = BarcodeApplicationProfile.GeneralDistribution })
                .Bounds(0, 0, 110, 33).ShowText())
            .Build();
        var output = await report.PaginateAsync();
        Assert.Contains(output.Diagnostics, d => d.Code == "GS118");
        var page = Assert.Single(output.Pages);
        Assert.Empty(page.Primitives.OfType<Layout.Primitives.DrawRectanglePrimitive>());
        Assert.Empty(page.Primitives.OfType<Layout.Primitives.DrawTextPrimitive>());
    }

    [Fact]
    public void Save_StructuredFields_RestoresExpressionsAndStableIds()
    {
        var definition = Create().Definition;
        var original = Assert.IsType<BarcodeElement>(Assert.Single(definition.Detail.Elements));
        IReportSerializer[] formats = [new RepJsonSerializer(), new RepxSerializer(), new OmniJsonSerializer(),
            new OmniPackageSerializer(), new RdlExporter()];
        foreach (var format in formats)
        {
            var restored = format.LoadFromBytes(format.SaveToBytes(definition));
            var items = restored.ReportHeader?.Elements ?? restored.Detail.Elements;
            Assert.Equal(original.Gs1, Assert.IsType<BarcodeElement>(Assert.Single(items)).Gs1);
        }
    }
}
