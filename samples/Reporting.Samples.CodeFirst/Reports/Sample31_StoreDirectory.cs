using Reporting.CodeFirst;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Three nested header levels, duplicate names and repeated headers on continuation pages.</summary>
public static class Sample31_StoreDirectory
{
    public static Report Build()
    {
        var products = (from region in new[] { "East", "West" }
                        from store in new[] { "Central", "Park" }
                        from category in new[] { "Books", "Games" }
                        from item in Enumerable.Range(1, 12)
                        select new { Region = region, Store = store, Category = category, Item = $"Product {item:00}" })
            .ToArray();

        return ReportBuilder.Create("Store directory")
            .Page(p => p.CustomPaper("Directory", 160, 120).Margins(10))
            .DataSource("Products", products)
            .DetailDataSet("Products")
            .Group("Region", "Fields.Region", g => g.RepeatHeader()
                .Header(h => h.Height(11)
                    .Text("Region: {Fields.Region}").At(0, 0).Size(140, 10).Bold()
                    .DocumentMapLabel("{Fields.Region}")))
            .Group("Store", "Fields.Store", g => g.RepeatHeader()
                .Header(h => h.Height(9)
                    .Text("Store: {Fields.Store}").At(4, 0).Size(136, 8).Bold()
                    .DocumentMapLabel("{Fields.Store}")))
            .Group("Category", "Fields.Category", g => g.RepeatHeader()
                .Header(h => h.Height(8)
                    .Text("{Fields.Category}").At(8, 0).Size(132, 7).Bold()
                    .DocumentMapLabel("{Fields.Category}")))
            .Detail(d => d.Height(7).Text("{Fields.Item}").At(12, 0).Size(128, 6))
            .Build();
    }
}
