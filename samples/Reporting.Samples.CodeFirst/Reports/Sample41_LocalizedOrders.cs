using Reporting.CodeFirst;
using Reporting.Expressions;
using Reporting.Globalization;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>One message shared by a report expression, an isolated Lua script and a host function.</summary>
public static class Sample41_LocalizedOrders
{
    public const string SourceName = "LocalizedOrders";
    private const string Summary = "Order {0} · {1:C2}";

    public static void Register(ExpressionFunctionRegistry functions) =>
        functions.Register("OrderSummary", (ReportMessages messages, string number, decimal total) =>
            messages.Tr("order.summary", number, total), "Sales", "Formats the current order.");

    public static Report Build() => ReportBuilder.Create("Localized orders")
        .Language("pt-BR")
        .Message("order.summary", Summary)
        .Translate("pt", "order.summary", Summary, "Pedido {0} · {1:C2}")
        .Translate("es", "order.summary", Summary, "{1:C2} · Pedido {0}")
        .Translate("pt", "title.Text", "Order summary", "Resumo dos pedidos")
        .Translate("es", "title.Text", "Order summary", "Resumen de pedidos")
        .UseFunctions(Register)
        .Script("lua", """
            function LuaSummary(number, total)
                return Tr("order.summary", number, total)
            end
            """)
        .DataSource(SourceName, new[]
        {
            new { Number = "A100", Total = 12.50m },
            new { Number = "B200", Total = 1234.75m }
        })
        .DetailDataSet(SourceName)
        .ReportHeader(header => header.Height(22)
            .Label("Order summary").Id("title").Bounds(0, 0, 170, 10).Bold()
            .Label("Tr()").Bounds(0, 12, 55, 7)
            .Label("Lua").Bounds(57, 12, 55, 7)
            .Label("C#").Bounds(114, 12, 55, 7))
        .Detail(detail => detail.Height(10)
            .Text("Tr('order.summary', Fields.Number, Fields.Total)").Id("direct").Bounds(0, 0, 56, 8)
            .Text("Code.LuaSummary(Fields.Number, Fields.Total)").Id("lua").Bounds(57, 0, 56, 8)
            .Text("Code.OrderSummary(Fields.Number, Fields.Total)").Id("host").Bounds(114, 0, 56, 8))
        .Build();
}
