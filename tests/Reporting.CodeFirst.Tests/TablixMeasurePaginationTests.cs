using FluentAssertions;
using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class TablixMeasurePaginationTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(22, 2)]
    [InlineData(30, 2)]
    [InlineData(100, 4)]
    public async Task PaginateAsync_MeasurementAndTiles_GroupEachRecordOnce(int minimumWidth, int expectedPages)
    {
        var store = new CountingGroupKey("North");
        var sales = new[] { new { Store = store, Period = "Jan", Amount = 7m }, new { Store = store, Period = "Feb", Amount = 9m } };
        var report = ReportBuilder.Create("Sales")
            .Page(p => p.CustomPaper("Narrow", 105, 110).Margins(5))
            .DataSource("Sales", sales)
            .ReportHeader(h => h.Height(10).Tablix(m => m.RowGroup("Fields.Store").ColumnGroup("Fields.Period")
                .Measure("Amount", "Fields.Amount").Measure("Records", "Fields.Amount", TablixAggregation.Count)
                .MinColumnWidth(minimumWidth)).At(0, 0).Size(95, 10))
            .Detail(d => d.Height(0)).Build();

        var pages = (await report.PaginateAsync()).Pages;
        pages.Should().HaveCount(expectedPages);
        store.ReadCount.Should().Be(sales.Length);
        foreach (var page in pages)
        {
            var rightMargin = page.PageSetup.PageWidth - page.PageSetup.Margins.Right;
            page.Primitives.Should().OnlyContain(p => p.Bounds.Right <= rightMargin);
        }
        var values = pages.SelectMany(page => page.Primitives.OfType<DrawTextPrimitive>())
            .Where(t => t.SemanticValue is not null).Select(t => t.SemanticValue);
        values.Should().Equal(7m, 1m, 9m, 1m);
        if (expectedPages == 2)
        {
            pages[0].Primitives.OfType<DrawTextPrimitive>().Select(t => t.Text).Should().Contain("Jan").And.NotContain("Feb");
            pages[1].Primitives.OfType<DrawTextPrimitive>().Select(t => t.Text).Should().Contain("Feb").And.NotContain("Jan");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PaginateAsync_OversizedPeriodOnBothAxes_PrintsEveryMeasureInItsOwnColumn(bool repeatHeaders)
    {
        var sales = Enumerable.Range(1, 6).SelectMany(store => Enumerable.Range(0, 2)
            .Select(period => new { Store = $"S{store}", Period = period == 0 ? "Jan" : "Feb", Amount = 10m * store + period })).ToArray();
        var report = ReportBuilder.Create("Tiled sales")
            .Page(p => p.CustomPaper("Short", 105, 50).Margins(5))
            .DataSource("Sales", sales)
            .ReportHeader(h => h.Height(10).Tablix(m => m.RowGroup("Fields.Store").ColumnGroup("Fields.Period")
                .Measure("Amount", "Fields.Amount").Measure("Records", "Fields.Amount", TablixAggregation.Count)
                .Measure("Double", "Fields.Amount * 2").MinColumnWidth(30).RepeatColumnHeaders(repeatHeaders))
                .At(0, 0).Size(95, 10))
            .Detail(d => d.Height(0)).Build();

        var pages = (await report.PaginateAsync()).Pages;
        pages.Should().HaveCount(6);
        string[][] titles = [["Amount", "Records"], ["Double", "Amount"], ["Records", "Double"]];
        string[][] periods = [["Jan"], ["Jan", "Feb"], ["Feb"]];
        var printed = Enumerable.Range(1, 6).ToDictionary(i => $"S{i}", _ => new List<object?>());
        for (int i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            var text = page.Primitives.OfType<DrawTextPrimitive>().ToList();
            bool hasHeaders = i < 3 || repeatHeaders;
            text.Where(t => t.Text is "Amount" or "Records" or "Double").Select(t => t.Text)
                .Should().Equal(hasHeaders ? titles[i % 3] : Array.Empty<string>());
            text.Where(t => t.Text is "Jan" or "Feb").Select(t => t.Text)
                .Should().Equal(hasHeaders ? periods[i % 3] : Array.Empty<string>());
            foreach (var row in text.GroupBy(t => t.Bounds.Y).Where(g => g.Any(t => t.SemanticValue is not null)))
            {
                var store = row.Single(t => t.SemanticValue is null).Text;
                var cells = row.Where(t => t.SemanticValue is not null).OrderBy(t => t.Bounds.X).ToArray();
                cells.Should().HaveCount(2);
                (cells[1].Bounds.X - cells[0].Bounds.X).ToMm().Should().BeApproximately(30, 0.05);
                printed[store].AddRange(cells.Select(t => t.SemanticValue));
            }
        }
        for (int i = 1; i <= 6; i++)
        {
            decimal jan = 10m * i, feb = jan + 1m;
            printed[$"S{i}"].Should().Equal(jan, 1m, 2m * jan, feb, 1m, 2m * feb);
        }
    }

    [Fact]
    public async Task PaginateAsync_NestedAxes_PreserveDistinctPathsAndTypedTotalsForEachMeasure()
    {
        var sales = new[]
        {
            new { Region = "A\u0001B", Store = "C", Year = "2025", Month = "Jan", Amount = -10m, Document = (string?)null },
            new { Region = "A\u0001B", Store = "C", Year = "2025", Month = "Jan", Amount = 2m, Document = (string?)"X" },
            new { Region = "A", Store = "B\u0001C", Year = "2026", Month = "Feb", Amount = 5m, Document = (string?)"Y" },
        };
        var report = ReportBuilder.Create("Nested sales").DataSource("Sales", sales)
            .ReportHeader(h => h.Height(10).Tablix(m => m.RowGroup("Fields.Region").RowGroup("Fields.Store")
                .ColumnGroup("Fields.Year").ColumnGroup("Fields.Month")
                .Measure("Amount", "Fields.Amount", style: s => s with { Format = "0.00" },
                    conditionalFormats: [new ConditionalFormat("Value < 0", Style.Default with { ForeColor = Color.Red })])
                .Measure("Records", "Fields.Document", TablixAggregation.Count)
                .RowSubtotals().ColumnSubtotals().TotalLabels(grandTotal: "Grand total")).At(0, 0).Size(180, 10))
            .Detail(d => d.Height(0)).Build();

        var text = (await report.PaginateAsync()).Pages.Single().Primitives.OfType<DrawTextPrimitive>().ToList();
        var rows = text.GroupBy(t => t.Bounds.Y).Where(g => g.Any(t => t.SemanticValue is not null))
            .Select(g => g.Where(t => t.SemanticValue is not null).OrderBy(t => t.Bounds.X).ToArray()).ToArray();
        decimal[] first = [-8, 1, -8, 1, 0, 0, 0, 0, -8, 1];
        decimal[] second = [0, 0, 0, 0, 5, 1, 5, 1, 5, 1];
        decimal[] total = [-8, 1, -8, 1, 5, 1, 5, 1, -3, 2];
        rows.Should().HaveCount(5);
        decimal[][] expected = [first, first, second, second, total];
        for (int r = 0; r < rows.Length; r++)
        {
            rows[r].Select(t => (decimal)t.SemanticValue!).Should().Equal(expected[r]);
        }
        text.Select(t => t.Text).Should().Contain(["Total 2025", "Total 2026", "Total A\u0001B", "Total A", "Grand total"]);
        rows[0][0].Style.ForeColor.Should().Be(Color.Red);
        rows[0][1].Style.ForeColor.Should().NotBe(Color.Red);
    }

    [Fact]
    public async Task PaginateAsync_SameMatrixInTwoDetails_PreparesMeasuresForEachParentRow()
    {
        var report = ReportBuilder.Create("Scaled sales")
            .DataSource("Parents", new[] { new { Factor = 0 }, new { Factor = 2 } })
            .DetailDataSet("Parents")
            .DataSource("Sales", new[] { new { Month = "Jan", Amount = 10m }, new { Month = "Jan", Amount = 20m } })
            .Detail(d => d.Height(10).Tablix(m => m.DataSet("Sales").RowGroup("Fields.Amount * Fields.Parents.Factor").ColumnGroup("Fields.Month")
                .Measure("Adjusted", "Fields.Amount * Fields.Parents.Factor")
                .Measure("Records", "Fields.Amount", TablixAggregation.Count)).At(0, 0).Size(120, 10)).Build();

        var values = (await report.PaginateAsync()).Pages.SelectMany(p => p.Primitives.OfType<DrawTextPrimitive>())
            .Where(t => t.SemanticValue is not null).Select(t => t.SemanticValue);
        values.Should().Equal(0m, 2m, 20m, 1m, 40m, 1m);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PaginateAsync_EmptyTiledMatrix_HonorsNoRowsMessageAndDeclaredHeight(bool showMessage)
    {
        var sales = new[] { new { Store = "North", Month = "Jan", Amount = 1m } }.Take(0);
        var report = ReportBuilder.Create("Empty matrix").DataSource("Sales", sales)
            .ReportHeader(h => h.Height(10).Tablix(m =>
            {
                m.RowGroup("Fields.Store").ColumnGroup("Fields.Month").Measure("Amount", "Fields.Amount")
                    .Measure("Records", "Fields.Amount", TablixAggregation.Count).RowSubtotals().ColumnSubtotals().MinColumnWidth(75);
                if (showMessage)
                {
                    m.NoRowsMessage("No sales");
                }
            }).At(0, 0).Size(180, 10))
            .ReportFooter(f => f.Height(10).Label("End").At(0, 0).Size(25, 5)).Build();

        var text = (await report.PaginateAsync()).Pages.Single().Primitives.OfType<DrawTextPrimitive>().ToArray();
        text.Select(t => t.Text).Should().Equal(showMessage ? ["No sales", "End"] : ["End"]);
        text.Should().OnlyContain(t => t.SemanticValue == null || t.Text == "End");
    }
}
