using Reporting.CodeFirst;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample23_StoreSalesMatrix
{
    public static Report Build()
    {
        var stores = new[]
        {
            new { Id = 1, Name = "Central" },
            new { Id = 2, Name = "North" },
            new { Id = 3, Name = "West" }
        };
        var sales = new[]
        {
            new { StoreId = 1, Category = "Books", Month = "Jan", Amount = 11.25m },
            new { StoreId = 1, Category = "Books", Month = "Jan", Amount = 8.75m },
            new { StoreId = 2, Category = "Books", Month = "Jan", Amount = 31.50m }
        };

        return ReportBuilder.Create("Sales by store")
            .DataSource("Stores", stores)
            .DataSource("Sales", sales)
            .Relation("StoreSales", "Stores", "Id", "Sales", "StoreId")
            .DetailDataSet("Stores")
            .Detail(d => d.Height(20)
                .Text("Store: {Fields.Name}").At(0, 0).Size(140, 6).Bold()
                .Tablix(t => t.DataSet("Sales").MasterRelation("StoreSales")
                    .RowGroup("Fields.Category").ColumnGroup("Fields.Month")
                    .Measure("Revenue", "Fields.Amount").NoRowsMessage("No sales"))
                .At(0, 7).Size(140, 12))
            .ReportFooter(f => f.Height(20)
                .Label("All stores").At(0, 0).Size(140, 6).Bold()
                .Tablix(t => t.DataSet("Sales")
                    .RowGroup("Fields.Category").ColumnGroup("Fields.Month")
                    .Measure("Revenue", "Fields.Amount"))
                .At(0, 7).Size(140, 12))
            .Build();
    }
}
