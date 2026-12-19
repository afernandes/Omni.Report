using System.Globalization;
using Reporting.Bands;
using Reporting.CodeFirst;
using Reporting.Elements;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample24_PaginatedSalesMatrix
{
    public static Report Build(bool byStore)
    {
        var stores = new[] { "North", "South", "West" }.Select(name => new { Name = name }).ToArray();
        var sales = (from store in Enumerable.Range(1, 2)
                     from product in Enumerable.Range(1, 12)
                     from period in Enumerable.Range(1, 4)
                     select new
                     {
                         Store = stores[store - 1].Name,
                         Product = $"P{product:00}",
                         Period = $"M{period:00}",
                         Amount = store * 100m + product + period / 100m
                     }).ToArray();
        var builder = ReportBuilder.Create(byStore ? "Sales by store and period" : "Consolidated sales")
            .Culture(CultureInfo.GetCultureInfo("en-US"))
            .Page(p => p.CustomPaper("Matrix", 122, 75).Margins(5))
            .DataSource("Sales", sales);
        if (byStore)
        {
            builder.DataSource("Stores", stores)
                .Relation("StoreSales", "Stores", "Name", "Sales", "Store")
                .DetailDataSet("Stores")
                .Detail(d => d.Height(12)
                    .Text("Store: {Fields.Name}").At(0, 0).Size(112, 6)
                    .Tablix(t => Configure(t, true)).Id("byStore").At(0, 6).Size(112, 6))
                .ReportFooter(f => f.Height(6).PageBreak(PageBreak.Start)
                    .Tablix(t => Configure(t, false)).Id("consolidated").At(0, 0).Size(112, 6));
        }
        else
        {
            builder.Detail(d => d.Height(6).Tablix(t => Configure(t, false)).Id("consolidated").At(0, 0).Size(112, 6));
        }
        if (byStore) builder.MatrixAnalysis("Stores", "byStore").AnalysisGroupBy(0);
        else builder.MatrixAnalysis("Sales", "consolidated", rectangular: true);
        return builder.Build();
    }

    private static void Configure(TablixBuilder matrix, bool related)
    {
        matrix.DataSet("Sales").RowGroup("Fields.Product").ColumnGroup("Fields.Period")
            .Corner(related ? "Store" : "All")
            .Measure("Amount", "Fields.Amount", style: s => s with { Format = "F2" })
            .Measure("Qty", "Fields.Amount", TablixAggregation.Count)
            .RowSubtotals().ColumnSubtotals().TotalLabels(grandTotal: "Total")
            .MinColumnWidth(22).RepeatColumnHeaders(true).NoRowsMessage("No sales");
        if (related) matrix.MasterRelation("StoreSales");
    }
}
