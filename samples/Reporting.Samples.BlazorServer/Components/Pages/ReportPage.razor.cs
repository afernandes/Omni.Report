using Microsoft.AspNetCore.Components;
using Reporting.Layout;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;

namespace Reporting.Samples.BlazorServer.Components.Pages;

public partial class ReportPage
{
    [Parameter] public string Name { get; set; } = "vendas";

    private RenderedReport? _rendered;
    private Reporting.Viewer.Blazor.ExcelAnalysis? _analysis;
    [SupplyParameterFromQuery(Name = "angle")] public int? Angle { get; set; }
    private int Orientation => Angle is 90 or 180 or 270 ? Angle.Value : 0;
    private (string Name, int Angle)? _lastReport;

    protected override async Task OnParametersSetAsync()
    {
        if (_lastReport == (Name, Orientation)) return;
        _lastReport = (Name, Orientation);
        _rendered = null;
        _analysis = null;
        StateHasChanged();

        if (FindLabel(Name) is { } label)
        {
            using var metrics = new SkiaRenderingContext();
            if (label is Sample40_Shipping) label = new Sample40_Shipping(Orientation);
            _rendered = Name == label.Slug ? await label.Build().PaginateAsync() : label.Record(metrics);
            return;
        }

        if (Name == "delivery-forms-canvas")
        {
            using var metrics = new SkiaRenderingContext();
            _rendered = Sample43_DeliveryForms.Record(metrics);
            return;
        }

        if (Name == "canvas")
        {
            using var measurer = new SkiaRenderingContext();
            _rendered = Sample05_CanvasLowLevel.Record(measurer);
            return;
        }

        var report = Name switch
        {
            "excel" => SampleExcelAnalysis.Build(),
            "vendas" => Sample01_VendasPorCliente.Build(),
            "espelho" => Sample02_EspelhoProdutos.Build(),
            "caixa" => Sample03_RelatorioCaixa.Build(),
            "nfce" => Sample04_CupomNfce.Build(),
            // RDL-style data providers — each uses a different IReportDataSource shipped
            // with OmniReport. The sample data (JSON / XML files) is copied into the
            // wwwroot/sample-data folder; the providers read it via FilePath on demand.
            "json" => Sample06_JsonPedidos.Build(),
            "xml" => Sample07_XmlRssFeed.Build(),
            "webservice" => Sample08_WebServiceApi.Build(),
            "filesystem" => Sample09_FileSystemLogs.Build(),
            "sqlite" => Sample11_AdoNetSqlite.Build(),
            "grande" => Sample16_RelatorioGrandePaginado.Build(),
            "estilos" => Sample17_EstilosVisuais.Build(),
            "matriz" => Sample18_MatrizGrande.Build(),
            "matrix-consolidated" => Sample24_PaginatedSalesMatrix.Build(byStore: false),
            "matrix-by-store" => Sample24_PaginatedSalesMatrix.Build(byStore: true),
            "delivery-forms" => Sample43_DeliveryForms.Build(),
            "print-calibration" => Sample44_PrintCalibration.Build(),
            "inventory-labels" => Sample27_InventoryLabels.Build(),
            "crosstab-largo" => Sample19_CrosstabLargo.Build(),
            _ => Sample01_VendasPorCliente.Build(),
        };
        var rendered = await report.PaginateAsync();
        _analysis = SampleExcelAnalysis.Create(report);
        _rendered = rendered;
    }

    private static ILabelExample? FindLabel(string name) =>
        ILabelExample.All.FirstOrDefault(e => name == e.Slug || name == e.Slug + "-canvas");

    private static string TitleFor(string name) => name switch
    {
        "excel" => "Excel · 100,000 records",
        "canvas" => "Canvas certificate and invoice",
        "vendas" => "Vendas por Cliente",
        "espelho" => "Espelho de Produtos",
        "caixa" => "Relatório de Caixa",
        "nfce" => "Cupom NFC-e",
        "json" => "Pedidos (JSON · data.results)",
        "xml" => "Blog Digest (RSS · XML XPath)",
        "webservice" => "Catálogo (REST · WebService)",
        "filesystem" => "Auditoria de Arquivos (FileSystem)",
        "sqlite" => "Vendas SQLite (ADO.NET)",
        "grande" => "Relatório Grande Paginado (26 páginas)",
        "matriz" => "Matriz Paginada (crosstab · 50 clientes × 4 produtos)",
        "crosstab-largo" => "Crosstab Largo (tiling de colunas · 12 clientes × 18 produtos)",
        "matrix-consolidated" => "Consolidated sales matrix",
        "matrix-by-store" => "Sales matrix by store",
        "inventory-labels" => "Inventory labels",
        "delivery-forms" => "Delivery forms · Code First",
        "delivery-forms-canvas" => "Delivery forms · Canvas",
        "print-calibration" => "Print calibration",
        _ when FindLabel(name) is { } label => label.Title + (name == label.Slug ? " · Code First" : " · Canvas"),
        _ => "Relatório",
    };
}
