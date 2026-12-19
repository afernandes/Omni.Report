using System.Globalization;
using Reporting.CodeFirst;
using Reporting.Elements;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample20_SalesMatrix
{
    public static Report Build(bool narrow = false)
    {
        var sales = new[]
        {
            new { Store = "Central", Month = "Jan", Quantity = 3, Revenue = 12.34m },
            new { Store = "Central", Month = "Jan", Quantity = 4, Revenue = 45.67m },
            new { Store = "Central", Month = "Feb", Quantity = 2, Revenue = 20.00m },
            new { Store = "North", Month = "Jan", Quantity = 1, Revenue = 9.99m },
        };
        return ReportBuilder.Create("Sales by store and month")
            .Culture(CultureInfo.GetCultureInfo("pt-BR"))
            .Page(p => p.A4().Portrait().Margins(15))
            .DataSource("Sales", sales)
            .Detail(d => d.Height(10).Tablix(m => m.DataSet("Sales")
                .RowGroup("Fields.Store").ColumnGroup("Fields.Month").Corner("Store")
                .Measure("Units", "Fields.Quantity", style: s => s with { Format = "N0" })
                .Measure("Revenue", "Fields.Revenue", style: s => s with { Format = "C2" })
                .RowSubtotals().ColumnSubtotals().TotalLabels(grandTotal: "Total")
                .MinColumnWidth(narrow ? 50 : 0)).Id("salesMatrix").At(0, 0).Size(180, 10))
            .MatrixAnalysis("Sales", "salesMatrix")
            .Build();
    }
}
