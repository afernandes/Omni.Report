using Reporting.CodeFirst;
using Reporting.Elements;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample21_OrderSchedule
{
    public static Report Build()
    {
        var orders = Enumerable.Range(1, 5).Select(i => new
        {
            Order = $"Order{i}", Pick = $"Pick{i}", Ship = $"Ship{i}",
            Start = $"Start{i}", End = $"End{i}",
        }).ToArray();

        return ReportBuilder.Create("Order schedule")
            .Page(p => p.CustomPaper("Schedule", 120, 55).Margins(10))
            .DataSource("Orders", orders)
            .ReportHeader(h => h.Height(6.5).Tablix(t => t.DataSet("Orders").TemplateRows(2, 2,
                new(0, 0, new LabelElement { Text = "Order" }, RowSpan: 2),
                new(0, 1, new LabelElement { Text = "Schedule" }, ColumnSpan: 2),
                new(1, 1, new LabelElement { Text = "Action" }),
                new(1, 2, new LabelElement { Text = "Time" }),
                new(2, 0, new TextBoxElement { Expression = "Fields.Order" }, RowSpan: 2),
                new(2, 1, new TextBoxElement { Expression = "Fields.Pick" }),
                new(2, 2, new TextBoxElement { Expression = "Fields.Start" }),
                new(3, 1, new TextBoxElement { Expression = "Fields.Ship" }),
                new(3, 2, new TextBoxElement { Expression = "Fields.End" })))
                .At(0, 0).Size(100, 6.5))
            .Detail(d => d.Height(0)).Build();
    }
}
