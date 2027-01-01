using Reporting.Components;
using Reporting.Samples.CodeFirst.Reports.RichText;
using Reporting.Samples.ExpiryBadge;
using Microsoft.AspNetCore.Components;
using System.Net.Http;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using static Microsoft.AspNetCore.Components.Web.RenderMode;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Samples.BlazorServer;
using Reporting.Samples.BlazorServer.Components;
using Reporting.Viewer.Blazor;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Samples.CodeFirst.Reports;
using ReportDef = Reporting.ReportDefinition;
namespace Reporting.Samples.BlazorServer.Components.Pages;

public partial class DesignerPage
{
    private readonly DesignerState _state = new()
    {
        Components = ReportComponentCatalog.Empty.With<ExpiryBadgeElement>(),
        // Rebind only public demo data. Report files contain the schema, not live rows.
        ResolvePreviewDataSources = definition => definition.Name == "Delivery notes" &&
            definition.DataSources.Any(source => source.Name == "Orders")
            ? Sample43_DeliveryForms.Build().DataSources
            : definition.DataSources.Any(source => source.Name == Sample42_LocalizedDashboard.SourceName)
            ? Sample42_LocalizedDashboard.Build().DataSources
            : definition.DataSources.Any(source => source.Name == Sample41_LocalizedOrders.SourceName)
            ? Sample41_LocalizedOrders.Build().DataSources
            : definition.DataSources.Any(source => source.Name == Sample28_OrderScripts.SourceName)
            ? Sample28_OrderScripts.Build().DataSources
            : definition.DataSources.Any(source => source.Name == Sample26_WatermarkedInvoice.SourceName)
                ? Sample26_WatermarkedInvoice.BuildCopies().DataSources
                : definition.Name == "Vendas por Cliente" && definition.DataSources.Any(source => source.Name == "Vendas")
                    ? Sample01_VendasPorCliente.Build().DataSources
                    : RichTextExample.All.FirstOrDefault(e => definition.DataSources.Any(s => s.Name == e.Source))
                        ?.Build().DataSources
    };
    private ReportDesigner? _designer;
    private Report? _trustedSample;
    private ReportDef? _approvedPreview;

    private ExcelAnalysis? ResolveExcelAnalysis(ReportDef current, IReadOnlyDictionary<string, object?> values)
    {
        // Do not execute expressions or bindings supplied by a modified or uploaded template.
        if (_trustedSample is null || current != _approvedPreview) return null;
        return SampleExcelAnalysis.Create(_trustedSample, values);
    }
    private string _status = "Pronto. Escolha um sample acima ou comece em branco.";

    private static Task<ReportDef?> ResolveChildAsync(string id, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(id == "Expiry" ? ExpiryBadgeReport.Build().Definition : null);
    }

    private void LoadBlank()
    {
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Sem título"));
        _status = "Novo relatório em branco carregado.";
    }

    private string PreviewTitle => T("Sampling");

    private Reporting.CodeFirst.Report PreviewExample()
    {
        var rows = Enumerable.Range(1, 100_000).Select(id => new { Product = $"Item {id}", Amount = id * 0.01m });
        return ReportBuilder.Create(PreviewTitle)
            .Parameters(parameters => parameters.Add<string>("Store", T("Store")))
            .DataSource("Orders", rows)
            .DataSource("Empty", rows.Take(0))
            .DetailDataSet("Orders")
            .Detail(detail => detail.Height(7).Text("{Fields.Product}").At(0, 0).Size(100, 6))
            .Build();
    }

    private void LoadSample(string name)
    {
        try
        {
            // Build the full Report (layout + its in-memory data registry), not just the
            // Definition — so the preview can render data-bound elements (charts/map/tablix)
            // populated, via DesignerState.PreviewDataRegistry.
            Reporting.CodeFirst.Report report = name switch
            {
                "excel" => SampleExcelAnalysis.Build(),
                "preview" => PreviewExample(),
                "vendas" => Sample01_VendasPorCliente.Build(),
                "espelho" => Sample02_EspelhoProdutos.Build(),
                "caixa" => Sample03_RelatorioCaixa.Build(),
                "nfce" => Sample04_CupomNfce.Build(),
                "dashboard" => Sample12_Dashboard.Build(),
                "tablix" => Sample13_TabelaProdutos.Build(),
                "watermarked-invoice" => Sample26_WatermarkedInvoice.BuildCopies(),
                "grouped-labels" => Sample36D_GroupedLabels.Build(),
                "rotated-symbols" => Sample36_RotatedLabels.BuildSymbols(),
                "rotated-rich" => Sample36_RotatedLabels.BuildRichText(),
                "rotated-labels" => Sample36_RotatedLabels.Build(),
                "receivables" => Sample35_Receivables.Build(),
                "styles" => Sample17_EstilosVisuais.Build(),
                "mapa" => Sample14_MapaFiliais.Build(),
                "sales-matrix" => Sample20_SalesMatrix.Build(),
                "store-directory" => Sample31_StoreDirectory.Build(),
                "store-sales-matrix" => Sample23_StoreSalesMatrix.Build(),
                "order-schedule" => Sample21_OrderSchedule.Build(),
                "delivery-forms" => Sample43_DeliveryForms.Build(),
                "print-calibration" => Sample44_PrintCalibration.Build(),
                "inventory-labels" => Sample27_InventoryLabels.Build(),
                "child" => ReportBuilder.Create("Product sheet")
                    .Detail(b => b.Height(42).Subreport("Expiry").Bounds(8, 4, 96, 30)).Build(),
                "expiry-badge" => ExpiryBadgeReport.Build(),
                "localized-orders" => Sample41_LocalizedOrders.Build(),
                "localized-dashboard" => Sample42_LocalizedDashboard.Build(),
                "order-scripts" => Sample28_OrderScripts.Build(),
                "matriz" => Sample18_MatrizGrande.Build(),
                "crosstab-largo" => Sample19_CrosstabLargo.Build(),
                _ => ILabelExample.All.FirstOrDefault(e => e.Slug == name)?.Build()
                    ?? RichTextExample.All.FirstOrDefault(e => e.Slug == name)?.Build() ?? Sample01_VendasPorCliente.Build(),
            };
            _state.LoadDefinition(report.Definition);
            _trustedSample = report;
            _approvedPreview = _state.BuildDefinition();
            var vm = _state.Report;
            _state.PreviewDataRegistry = report.DataSources; // feed the sample's data to the preview
            var elementCount = vm.Bands.Sum(b => b.Elements.Count);
            _status = $"Sample '{name}' carregado — {vm.Bands.Count} banda(s), {elementCount} elemento(s). " +
                      "Clique em Pré-visualizar para ver com dados.";
        }
        catch (Exception ex)
        {
            _status = $"Erro ao carregar '{name}': {ex.Message}";
        }
    }

    private void LoadSqliteSample()
    {
        try
        {
            DemoSqliteReport.SeedInto(_state);
            _status = $"DB SQLite carregado · 2 fontes (Clientes + Pedidos) · 1 relação · 2 parâmetros · arquivo: {DemoSqliteDatabase.Path}";
        }
        catch (Exception ex)
        {
            _status = $"Erro ao montar sample SQLite: {ex.Message}";
        }
    }

    private void OnReportSaved(byte[] bytes)
    {
        _status = $"Relatório salvo ({bytes.Length} bytes).";
    }

}
