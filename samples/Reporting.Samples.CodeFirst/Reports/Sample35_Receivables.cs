using Reporting.CodeFirst;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Outstanding invoices with a theme slot, inherited alignment and independent row rules.</summary>
public static class Sample35_Receivables
{
    public static Report Build(int count = 80, bool rules = true)
    {
        var rows = Enumerable.Range(1, count).Select(id => new
        {
            Invoice = id,
            Amount = id % 4 == 0 ? -125.50m : 250.75m,
            DaysLate = id % 3 == 0 ? 14 : 0
        });
        return ReportBuilder.Create("Receivables")
            .DataSource("Invoices", rows).DetailDataSet("Invoices")
            .NamedStyle("Number", s => s with { HorizontalAlignment = HorizontalAlignment.Right })
            .NamedStyle("Amount", s => s with { BasedOn = "Number", Format = "N2" })
            .PageHeader(h => h.Height(10)
                .Label("Invoice").Bounds(0, 0, 50, 8)
                .Label("Days overdue").Bounds(55, 0, 50, 8)
                .Label("Balance").Bounds(115, 0, 50, 8).BasedOn("Number"))
            .Detail(d =>
            {
                d.Height(7)
                    .Text("Fields.Invoice").Bounds(0, 0, 50, 7)
                    .Text("Fields.DaysLate").Bounds(55, 0, 50, 7)
                    .Text("Fields.Amount").Bounds(115, 0, 50, 7).BasedOn("Amount");
                if (rules)
                {
                    d.ConditionalFormat("Fields.Amount < 0", new Style(ForeColor: Color.Red))
                        .ConditionalFormat("Fields.DaysLate > 0", Style.Default.WithFontStyle(FontStyle.Bold));
                }
            }).Build();
    }

    public static ReportTheme Theme(string name, string version, Color fill) =>
        new(name, version, new Dictionary<string, Style>
        {
            ["Amount"] = new Style(BackgroundColor: fill, Font: new Font("Arial", 10))
        });
}
