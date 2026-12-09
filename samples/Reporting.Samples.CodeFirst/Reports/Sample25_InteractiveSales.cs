using System.Globalization;
using Reporting.CodeFirst;
using Reporting.Parameters;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample25_InteractiveSales
{
    public const string DetailName = "Sale lines";
    private const string StoreFilter = "Fields.Region == Parameters.Region && Fields.Store == Parameters.Store" +
        " && Fields.Amount >= Parameters.MinimumAmount && Fields.SoldAt >= Parameters.StartAt";

    public static Report BuildSummary() => CreateReport("Sales overview")
        .DataSourceFilter(StoreFilter)
        .ReportHeader(h => h.Height(7).Text("{Parameters.Region} / {Parameters.Store}").At(0, 0).Size(110, 6))
        .Detail(b => b.Height(7)
            .Tablix(t => t.DataSet("Sales").RowGroup("Fields.Product").ColumnGroup("Fields.Period")
                .Corner("Product").Measure("Amount", "Fields.Amount", style: s => s with { Format = "F2" })
                .MinColumnWidth(23).RepeatColumnHeaders(true).NoRowsMessage("No sales"))
            .At(0, 0).Size(112, 7)
            .Drillthrough(DetailName, new("Region", "Fields.Region"), new("Store", "Fields.Store"),
                new("Product", "Fields.Product"), new("Period", "Fields.Period"),
                new("StartAt", "Parameters.StartAt"), new("MinimumAmount", "Parameters.MinimumAmount")))
        .Build();

    public static Report BuildDetail() => CreateReport(DetailName)
        .Parameters(p => p.Add<string>("Product").Add<string>("Period"))
        .DataSourceFilter(StoreFilter + " && Fields.Product == Parameters.Product && Fields.Period == Parameters.Period")
        .DetailDataSet("Sales")
        .ReportHeader(h => h.Height(7)
            .Text("{Parameters.Store} / {Parameters.Product} / {Parameters.Period}").At(0, 0).Size(110, 6))
        .Detail(b => b.Height(6).Text("{Fields.Id}").At(0, 0).Size(64, 6)
            .Text("{Fields.Amount:F2}").At(68, 0).Size(38, 6))
        .Build();

    private static ReportBuilderRoot CreateReport(string name)
    {
        var stores = new[]
        {
            new { Region = "South", Store = "Curitiba" },
            new { Region = "South", Store = "Londrina" },
            new { Region = "North", Store = "Belem" },
            new { Region = "North", Store = "Manaus" }
        };
        var sales = (from index in Enumerable.Range(0, stores.Length)
                     from product in Enumerable.Range(1, 12)
                     from month in Enumerable.Range(1, 4)
                     from line in Enumerable.Range(1, 2)
                     select new
                     {
                         stores[index].Region,
                         stores[index].Store,
                         Product = $"P{product:00}",
                         Period = $"M{month:00}",
                         SoldAt = new DateTime(2026, month, product, 12, 0, 0),
                         Id = $"{stores[index].Store}-{product:00}-{month:00}-{line}",
                         Amount = (index + 1) * 100m + product + month / 10m + line / 100m
                     }).ToArray();
        return ReportBuilder.Create(name).Culture(CultureInfo.GetCultureInfo("en-US"))
            .Page(p => p.CustomPaper("Sales", 122, 75).Margins(5))
            .Parameters(p => p.Add<string>("Region", defaultValue: "South",
                    availableValues: ParameterAvailableValues.FromList(new("South"), new("North")))
                .Add<string>("Store", defaultValue: "Curitiba",
                    availableValues: ParameterAvailableValues.FromCascadingQuery("Stores", "Store", "Region", "Region"))
                .Add<DateTime>("StartAt", prompt: "Sold from", defaultValue: new DateTime(2026, 1, 1))
                .Add<decimal>("MinimumAmount", prompt: "Minimum line amount", defaultValue: 0m))
            .DataSource("Stores", stores)
            .DataSource("Sales", sales);
    }
}
