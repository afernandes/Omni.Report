using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Paper;
using Reporting.Parameters;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Localized captions with invariant identifiers, parameter values and navigation targets.</summary>
public static class Sample42_LocalizedDashboard
{
    public const string SourceName = "DashboardOrders";

    public static Report Build() => ReportBuilder.Create("Localized dashboard")
        .Language("en-US")
        .Page(page => page.A4().Margins(15).Watermark(new PageWatermark { Text = new("Draft") }))
        .Parameters(parameters => parameters.Add<string>("Region", "Region", "N",
            availableValues: ParameterAvailableValues.FromList(new("N", "North"), new("S", "South")),
            description: "Choose a region", validationMessage: "A region is required"))
        .DataSource(SourceName, new[]
        {
            new { Region = "N", Month = "01", Amount = 120m },
            new { Region = "S", Month = "02", Amount = 180m }
        })
        .Translate("pt", "Parameters.Region.Prompt", "Region", "Região")
        .Translate("pt", "Parameters.Region.Description", "Choose a region", "Escolha uma região")
        .Translate("pt", "Parameters.Region.ValidationMessage", "A region is required", "Informe a região")
        .Translate("pt", "Parameters.Region.Values.N.Label", "North", "Norte")
        .Translate("pt", "Parameters.Region.Values.S.Label", "South", "Sul")
        .Translate("pt", "Page.Watermark.Text", "Draft", "Rascunho")
        .Translate("pt", "intro.Paragraphs.0.Runs.0.Value", "Overview ", "Resumo ")
        .Translate("pt", "intro.Paragraphs.0.Runs.1.Value", "Region {Parameters.Region}", "Região {Parameters.Region}")
        .Translate("pt", "intro.DocumentMapLabel", "Overview", "Resumo")
        .Translate("pt", "sales.Title", "Monthly sales", "Vendas mensais")
        .Translate("pt", "sales.Series.0.Name", "Revenue", "Receita")
        .Translate("pt", "sales.CategoryAxisTitle", "Month", "Mês")
        .Translate("pt", "sales.ValueAxisTitle", "Amount", "Valor")
        .Translate("pt", "progress.Title", "Progress", "Progresso")
        .Translate("pt", "status.Title", "Trend", "Tendência")
        .Translate("pt", "corner.Text", "Region", "Região")
        .Translate("pt", "matrix.Measures.amount.Title", "Sales", "Vendas")
        .Translate("pt", "matrix.Measures.count.Title", "Orders", "Pedidos")
        .Translate("pt", "matrix.GrandTotalLabel", "Overall", "Total geral")
        .Translate("pt", "matrix.NoRowsMessage", "No sales", "Sem vendas")
        .ReportHeader(header => header.Height(90)
            .Text(text => text.Literal("Overview ", run => run.Bold().Action(ElementAction.ToUrl("https://example.org/")))
                .Template("Region {Parameters.Region}"))
            .Id("intro").Bookmark("overview").DocumentMapLabel("Overview").Bounds(0, 0, 170, 10)
            .Chart(ChartKind.Bar, "Monthly sales", "Month", "Amount").Id("sales")
            .Series("Revenue", "Fields.Month", "Fields.Amount").Bounds(0, 12, 110, 72)
            .Gauge("75", title: "Progress").Id("progress").Bounds(115, 12, 55, 35)
            .Indicator("1", title: "Trend").Id("status").State(0, 2).Bounds(115, 50, 55, 32))
        .Detail(detail => detail.Height(48)
            .Tablix(table => table.DataSet(SourceName).Corner("Region", "corner")
                .RowGroup("Fields.Region").ColumnGroup("Fields.Month")
                .Measure("Sales", "Fields.Amount", id: "amount")
                .Measure("Orders", "Fields.Amount", TablixAggregation.Count, id: "count")
                .RowSubtotals().TotalLabels("Total {0}", "Overall").NoRowsMessage("No sales"))
            .Id("matrix").Bounds(0, 0, 170, 45))
        .Build();
}
