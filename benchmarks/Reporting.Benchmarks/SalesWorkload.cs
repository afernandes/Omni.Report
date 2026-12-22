using System.Globalization;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Styling;

namespace Reporting.Benchmarks;

internal static class SalesWorkload
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");
    private const int GroupSize = 25;
    private static decimal Amount(int id) => (1 + id % 7) * (3.95m + id % 991 * 0.13m);
    private static string Product(int id) => $"SKU-{id % 347:D4}";

    internal static Report Build(int count, bool rich)
    {
        var rows = Enumerable.Range(1, count).Select(id => new
        {
            Id = id,
            Store = (id - 1) / GroupSize + 1,
            Product = Product(id),
            Amount = Amount(id)
        }).ToArray();
        return ReportBuilder.Create("Sales")
            .Culture(Culture)
            .Page(p => p.A4().Margins(15))
            .DataSource("Sales", rows)
            .DetailDataSet("Sales")
            .Group("Store", "Fields.Store", g => g
                .StartOnNewPage()
                .Header(h => h.Height(9).Text("Store {Fields.Store}").Bounds(0, 0, 180, 7).Bold())
                .Detail(d =>
                {
                    d.Height(9.5);
                    if (rich)
                    {
                        d.Text(t => t.Literal("Order ").Expression("Fields.Id", r => r.Bold())
                            .Literal(" | ").Expression("Fields.Product")
                            .Literal(" | BRL ").Expression("Fields.Amount", r => r.Color(Color.Blue).Format("0.00")));
                    }
                    else
                    {
                        d.Text("Order {Fields.Id} | {Fields.Product} | BRL {Fields.Amount:0.00}");
                    }
                    d.Bounds(0, 0, 180, 7).Font("Arial", 10);
                })
                .Footer(f => f.Height(9).Text("Subtotal BRL {Sum(Fields.Amount, 'Group'):0.00}")
                    .Bounds(0, 0, 180, 7).Bold()))
            .Build();
    }

    internal static RenderedReport Record(int count, bool rich, ITextMeasurer measurer)
    {
        using var recorder = new RecordingRenderingContext(measurer);
        foreach (var ids in Enumerable.Range(1, count).Chunk(GroupSize))
        {
            recorder.DrawPage(PhysicalPageSetup.A4Portrait, page =>
            {
                page.Text($"Store {(ids[0] - 1) / GroupSize + 1}", b => b.At(15, 15).Size(180, 7).Font("Arial", 10, FontStyle.Bold));
                double y = 24;
                foreach (var id in ids)
                {
                    if (rich)
                    {
                        page.FormattedText(t => t.At(15, y).Width(180)
                            .Literal("Order ").Literal($"{id}", r => r.Bold())
                            .Literal($" | {Product(id)} | BRL ").Literal(Amount(id).ToString("0.00", Culture), r => r.Color(Color.Blue)));
                    }
                    else
                    {
                        page.Text(string.Create(Culture, $"Order {id} | {Product(id)} | BRL {Amount(id):0.00}"),
                            b => b.At(15, y).Size(180, 7).Font("Arial", 10));
                    }
                    y += 9.5;
                }
                page.Text(string.Create(Culture, $"Subtotal BRL {ids.Sum(Amount):0.00}"),
                    b => b.At(15, y).Size(180, 7).Font("Arial", 10, FontStyle.Bold));
            });
        }
        return recorder.ToRenderedReport("Sales");
    }
}
