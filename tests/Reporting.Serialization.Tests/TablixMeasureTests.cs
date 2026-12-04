using System.Text;
using System.Xml.Linq;
using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class TablixMeasureTests
{
    [Theory]
    [InlineData(true, "\"measureTitle\"", "\"tituloMedida\"")]
    [InlineData(false, "MeasureTitle=", "TituloMedida=")]
    public void Load_LegacyMeasureTitle_PreservesTitleAndSavesWithEnglishKey(bool json, string key, string legacyKey)
    {
        IReportSerializer serializer = json ? new RepJsonSerializer() : new RepxSerializer();
        var definition = CreateReport(m => m.Measure("Revenue", "Fields.Revenue")).Definition;
        var document = Encoding.UTF8.GetString(serializer.SaveToBytes(definition));
        document.Should().Contain(key).And.NotContain(legacyKey);

        var legacyDocument = document.Replace(key, legacyKey, StringComparison.Ordinal);
        var reloaded = serializer.LoadFromBytes(Encoding.UTF8.GetBytes(legacyDocument));
        reloaded.Should().Be(definition);
        Encoding.UTF8.GetString(serializer.SaveToBytes(reloaded)).Should().Contain(key).And.NotContain(legacyKey);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    public async Task PaginateAsync_RoundTrippedMeasures_PreserveOrderStylesValuesAndSubtotals(int measureCount, bool json)
    {
        var report = CreateReport(matrix =>
        {
            matrix.Measure("Quantity", "Fields.Quantity", style: s => s with { Format = "N0" })
                .Measure("Revenue", "Fields.Revenue", style: s => s with { Format = "C2" },
                    conditionalFormats: [new ConditionalFormat("Value > 50", Style.Default with { ForeColor = Color.Red })])
                .RowSubtotals().ColumnSubtotals();
            if (measureCount == 3)
            {
                matrix.Measure("Documents", "Fields.Document", TablixAggregation.Count);
            }
        });
        var original = report.Definition;
        var reloaded = json
            ? new RepJsonSerializer().LoadFromBytes(new RepJsonSerializer().SaveToBytes(original))
            : new RepxSerializer().LoadFromBytes(new RepxSerializer().SaveToBytes(original));
        reloaded.Should().Be(original);
        var result = await new Report(reloaded, report.DataSources).PaginateAsync();
        result.Diagnostics.Should().BeEmpty();
        var textRuns = result.Pages.Single().Primitives.OfType<DrawTextPrimitive>().ToList();
        var headers = textRuns.Where(t => t.Text == "Quantity" || t.Text == "Revenue" || t.Text == "Documents")
            .OrderBy(t => t.Bounds.X).Select(t => t.Text);
        string[] titles = measureCount == 2 ? ["Quantity", "Revenue"] : ["Quantity", "Revenue", "Documents"];
        headers.Should().Equal(titles.Concat(titles).Concat(titles)); // Jan, Feb, Total
        var rows = textRuns.Where(t => t.SemanticValue is decimal).GroupBy(t => t.Bounds.Y)
            .OrderBy(g => g.Key).Select(g => g.OrderBy(t => t.Bounds.X).ToArray()).ToArray();
        rows.Should().HaveCount(3);
        decimal[] central = measureCount == 2 ? [7m, 58.01m, 2m, 20m, 9m, 78.01m] : [7m, 58.01m, 1m, 2m, 20m, 1m, 9m, 78.01m, 2m];
        decimal[] north = measureCount == 2 ? [1m, 9.99m, 0m, 0m, 1m, 9.99m] : [1m, 9.99m, 1m, 0m, 0m, 0m, 1m, 9.99m, 1m];
        decimal[] total = measureCount == 2 ? [8m, 68m, 2m, 20m, 10m, 88m] : [8m, 68m, 2m, 2m, 20m, 1m, 10m, 88m, 3m];
        rows[0].Select(t => (decimal)t.SemanticValue!).Should().Equal(central);
        rows[1].Select(t => (decimal)t.SemanticValue!).Should().Equal(north);
        rows[2].Select(t => (decimal)t.SemanticValue!).Should().Equal(total);
        rows[0][1].Style.ForeColor.Should().Be(Color.Red);
        rows[1][1].Style.ForeColor.Should().NotBe(Color.Red);
    }

    [Fact]
    public async Task Cell_CalledTwice_ReplacesOnlyTheLegacyMeasure()
    {
        var report = CreateReport(m => m.Cell("Fields.Quantity").Measure("Documents", "Fields.Document", TablixAggregation.Count)
            .Cell("Fields.Revenue", s => s with { Format = "N3" }));
        var measures = report.Definition.ReportHeader!.Elements.OfType<TablixElement>().Single().GetMeasureCells();
        measures.Select(m => m.MeasureTitle).Should().Equal(null, "Documents");
        var textRuns = (await report.PaginateAsync()).Pages.Single().Primitives.OfType<DrawTextPrimitive>().ToList();
        textRuns.Should().Contain(t => t.Text == "Measure 1");
        textRuns.Should().Contain(t => Equals(t.SemanticValue, 58.01m));
    }

    [Fact]
    public async Task PaginateAsync_UnorderedLegacyCells_OrdersByColumnOrRetainsFirstIrregularCell()
    {
        var report = CreateReport(m => m.Cell("Fields.Quantity"));
        var header = report.Definition.ReportHeader!;
        var matrix = header.Elements.OfType<TablixElement>().Single();
        var first = matrix.Cells.Single(c => c.Content is TextBoxElement);
        var second = new TablixCell(1, 2, new TextBoxElement { Name = "Revenue", Expression = "Fields.Revenue" });
        var ordered = matrix with { Cells = new([second, first]) };
        ordered.GetMeasureCells().Should().Equal(first, second);
        var irregular = matrix with { Cells = new([second with { RowIndex = 2 }, first]) };
        var definition = report.Definition with
        {
            ReportHeader = header with { Elements = new EquatableArray<ReportElement>([irregular]) },
        };
        var result = await new Report(definition, report.DataSources).PaginateAsync();
        result.Diagnostics.Should().ContainSingle(d => d.Code == "ORL025");
        var textRuns = result.Pages.Single().Primitives.OfType<DrawTextPrimitive>().ToList();
        textRuns.Should().Contain(t => Equals(t.SemanticValue, 58.01m));
        textRuns.Should().NotContain(t => t.Text == "Revenue");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PaginateAsync_CompoundExpression_AggregatesOperandsFromEachRecord(bool explicitSource)
    {
        var report = CreateReport(m =>
        {
            if (explicitSource)
            {
                m.DataSet("Sales");
            }
            m.Measure("Product", "Fields.Sales.Revenue * Fields.Quantity")
                .Measure("Documents", "Fields.Document", TablixAggregation.Count);
        });
        var result = await report.PaginateAsync();
        result.Diagnostics.Should().BeEmpty();
        var firstRow = result.Pages.Single().Primitives.OfType<DrawTextPrimitive>()
            .Where(t => t.SemanticValue is decimal).Take(4).Select(t => (decimal)t.SemanticValue!);
        firstRow.Should().Equal(219.70m, 1m, 40m, 1m);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PaginateAsync_FractionalCents_ReconcilesByStableKey(bool negative, bool reverseOrder)
    {
        decimal value = negative ? -0.005m : 0.005m;
        var sales = new[] { new { Store = "A", Month = "Jan", Revenue = value }, new { Store = "B", Month = "Jan", Revenue = value } };
        var report = ReportBuilder.Create("Cents")
            .DataSource("Sales", reverseOrder ? sales.Reverse().ToArray() : sales)
            .ReportHeader(h => h.Height(40).Tablix(m => m.RowGroup("Fields.Store").ColumnGroup("Fields.Month")
                .Measure("Revenue", "Fields.Revenue", style: s => s with { Format = "C2" }).RowSubtotals().TotalLabels(grandTotal: "Grand total"))
                .At(0, 0).Size(120, 35)).Build();
        var rows = (await report.PaginateAsync()).Pages.Single().Primitives.OfType<DrawTextPrimitive>()
            .GroupBy(t => t.Bounds.Y).Where(g => g.Any(t => t.SemanticValue is decimal))
            .ToDictionary(g => g.First(t => t.SemanticValue is null).Text, g => (decimal)g.Single(t => t.SemanticValue is decimal).SemanticValue!);
        rows["A"].Should().Be(negative ? -0.01m : 0.01m);
        rows["B"].Should().Be(0m);
        rows["Grand total"].Should().Be(rows["A"] + rows["B"]);
    }

    [Fact]
    public async Task PaginateAsync_HorizontalPageBreak_RepeatsPeriodAndMeasureTitles()
    {
        var report = ReportBuilder.Create("Narrow matrix")
            .Page(p => p.A4().Portrait().Margins(15))
            .DataSource("Data", new[] { new { Store = "Central", Month = "Jan", Revenue = 58.01m, Quantity = 7 } })
            .ReportHeader(h => h.Height(20).Tablix(m => m.RowGroup("Fields.Store").ColumnGroup("Fields.Month")
                .Measure("Items", "Fields.Quantity").Measure("Revenue", "Fields.Revenue").MinColumnWidth(75))
                .At(0, 0).Size(180, 40)).Detail(d => d.Height(0)).Build();
        var pages = (await report.PaginateAsync()).Pages;
        pages.Should().HaveCount(2);
        var first = pages[0].Primitives.OfType<DrawTextPrimitive>().ToArray();
        var second = pages[1].Primitives.OfType<DrawTextPrimitive>().ToArray();
        first.Select(t => t.Text).Should().Contain(["Central", "Jan", "Items"]);
        second.Select(t => t.Text).Should().Contain(["Central", "Jan", "Revenue"]);
        first.Where(t => t.SemanticValue is decimal).Should().ContainSingle(t => Equals(t.SemanticValue, 7m));
        second.Where(t => t.SemanticValue is decimal).Should().ContainSingle(t => Equals(t.SemanticValue, 58.01m));
    }

    [Fact]
    public async Task PaginateAsync_UnsupportedLegacyAggregate_IdentifiesExpressionInDiagnostic()
    {
        var report = CreateReport(m => m.Cell("Avg(Fields.Revenue)"));
        var result = await report.PaginateAsync();
        result.Diagnostics.Should().ContainSingle(d => d.Code == "ORL026" && d.Message.Contains("Avg(Fields.Revenue)"));
    }

    [Fact]
    public async Task Save_EqualMeasureExpressionsAndTotals_PreservesColumnsAndFormats()
    {
        var report = CreateReport(m => m.Measure("Units", "Fields.Quantity", style: s => s with { Format = "N0" })
            .Measure("Adjusted", "Fields.Quantity", style: s => s with { Format = "N2" },
                conditionalFormats: [new ConditionalFormat("Value > 1", Style.Default with { ForeColor = Color.Red })])
            .RowSubtotals().ColumnSubtotals());
        var rdl = new RdlExporter();
        var bytes = rdl.SaveToBytes(report.Definition);
        var definition = rdl.LoadFromBytes(bytes);
        var matrix = definition.ReportHeader!.Elements.OfType<TablixElement>().Single();
        var expected = report.Definition.ReportHeader!.Elements.OfType<TablixElement>().Single();
        matrix.GetMeasureCells().Should().Equal(expected.GetMeasureCells());
        matrix.RowSubtotals.Should().BeTrue();
        matrix.ColumnSubtotals.Should().BeTrue();
        var reloaded = await new Report(definition, report.DataSources).PaginateAsync();
        var original = await report.PaginateAsync();
        var expectedValues = original.Pages[0].Primitives.OfType<DrawTextPrimitive>().Select(t => (t.Text, t.SemanticValue));
        reloaded.Pages[0].Primitives.OfType<DrawTextPrimitive>().Select(t => (t.Text, t.SemanticValue)).Should().Equal(expectedValues);
    }

    [Fact]
    public void Load_StandardRdlWithRepeatedMeasuresAndStaticColumns_UsesDeclaredLeafPositions()
    {
        var report = CreateReport(m => m.Measure("Gross", "Fields.Revenue", style: s => s with { Format = "C2" })
            .Measure("Precise", "Fields.Revenue", style: s => s with { Format = "N4" }).ColumnSubtotals());
        var rdl = new RdlExporter();
        var document = XDocument.Load(new MemoryStream(rdl.SaveToBytes(report.Definition)));
        XNamespace ns = document.Root!.Name.Namespace;
        document.Descendants(ns + "CustomProperties").Remove();
        document.Descendants(ns + "DataElementName").Remove();
        var members = document.Descendants(ns + "TablixColumnHierarchy").Single().Element(ns + "TablixMembers")!;
        members.AddFirst(new XElement(ns + "TablixMember"));
        var body = document.Descendants(ns + "TablixBody").Single();
        var columns = body.Element(ns + "TablixColumns")!;
        columns.AddFirst(new XElement(columns.Elements().First()));
        var cells = body.Descendants(ns + "TablixCells").Single();
        var note = new XElement(cells.Elements().First());
        note.Descendants(ns + "Value").First().Value = "Note";
        cells.AddFirst(note);
        var definition = rdl.LoadFromBytes(Encoding.UTF8.GetBytes(document.ToString()));
        var matrix = definition.ReportHeader!.Elements.OfType<TablixElement>().Single();
        matrix.GetMeasureCells().Select(c => c.MeasureTitle).Should().Equal("Gross", "Precise");
        matrix.GetMeasureCells().Select(c => c.Content!.Style.Format).Should().Equal("C2", "N4");
        matrix.ColumnSubtotals.Should().BeTrue();
        definition.Metadata["ImportWarnings"].Should().Contain("static column 1");
    }

    [Fact]
    public void Save_ImplicitSumAndQualifiedCount_EmitsScopedRdlAndRestoresSourceExpressions()
    {
        var report = CreateReport(m => m.DataSet("Sales").Cell("2 * (Fields.Revenue + 1)")
            .Measure("Receipts", "Fields.Sales.Document", TablixAggregation.Count));
        var rdl = new RdlExporter();
        var bytes = rdl.SaveToBytes(report.Definition);
        var xml = XDocument.Load(new MemoryStream(bytes));
        var values = xml.Descendants().Where(e => e.Name.LocalName == "Value").Select(e => e.Value);
        values.Should().Contain("=Sum(2 * (Fields!Revenue.Value + 1))").And.Contain("=Count(Fields!Document.Value)");
        var header = xml.Descendants().Single(e => e.Name.LocalName == "Value" && e.Value == "Measure 1");
        header.Value = "Adjusted revenue";
        var reloaded = rdl.LoadFromBytes(Encoding.UTF8.GetBytes(xml.ToString())).ReportHeader!.Elements.OfType<TablixElement>().Single();
        reloaded.GetMeasureCells()[0].MeasureTitle.Should().Be("Adjusted revenue");
        reloaded.GetMeasureCells().Select(c => ((TextBoxElement)c.Content!).Expression)
            .Should().Equal("2 * (Fields.Revenue + 1)", "Count(Fields.Sales.Document)");
    }

    private static Report CreateReport(Action<TablixBuilder> configure)
    {
        var sales = new[]
        {
            new { Store = "Central", Month = "Jan", Quantity = 3, Revenue = 12.34m, Document = (string?)"A" },
            new { Store = "Central", Month = "Jan", Quantity = 4, Revenue = 45.67m, Document = (string?)null },
            new { Store = "Central", Month = "Feb", Quantity = 2, Revenue = 20m, Document = (string?)"B" },
            new { Store = "North", Month = "Jan", Quantity = 1, Revenue = 9.99m, Document = (string?)"C" },
        };
        return ReportBuilder.Create("Sales")
            .DataSource("Sales", sales)
            .ReportHeader(h => h.Height(45).Tablix(m =>
            {
                m.RowGroup("Fields.Store").ColumnGroup("Fields.Month").Corner("Store");
                configure(m);
            }).At(0, 0).Size(180, 40)).Build();
    }
}
