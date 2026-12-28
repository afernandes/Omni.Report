using Microsoft.JSInterop;
using Reporting.Viewer.Blazor;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.Features.Output;
using Reporting.Designer.Blazor.Services;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private DesignerOutputSession _output = default!;
    private DesignerAlert? _alert;

    private void DismissAlert() => _alert = null;

    private DesignerOutputSession CreateOutputSession() => new(
        _preview,
        Services.GetService<IExporterRegistry>(),
        () => PreviewAsync(),
        () => Services.GetService<IDesignerPrintService>() ?? new BrowserPrintService(Js,
            BrowserReportOutput.ResolvePdfFactory(Services)),
        DownloadDocumentAsync,
        Logger)
    {
        Changed = StateHasChanged,
        Localize = key => T(key),
        ExportFailed = async (descriptor, error) =>
        {
            _alert = new("Export failed", T("Could not export to {0}: {1}", descriptor.Label, error.Message));
            if (_problemsOpen) await AnalyzeAsync();
        }
    };

    private Task OnExport(ExporterDescriptor descriptor) => ExportAsync(descriptor, refresh: false);

    private Task ExportAsync(ExporterDescriptor descriptor, bool refresh)
    {
        if (_output.IsBusy || descriptor is null) return Task.CompletedTask;
        DismissAlert();
        if (descriptor.Exporter is Reporting.Output.IExcelExporter exporter)
        {
            return _output.WithDocumentAsync(refresh, (document, _) =>
            {
                _excelDocument = document;
                _excelExporter = exporter;
                return Task.CompletedTask;
            });
        }
        return _output.ExportAsync(descriptor, refresh);
    }

    private Task OnPrint() => _output.RequestPrintAsync(refresh: false);

    // RDL export is a DEFINITION serialization (the native model projected to RDL), not a render export — so it
    // goes straight through the RDL serializer, not the IExporterRegistry (which renders to PDF/XLSX/…).
    private async Task OnExportRdl()
    {
        byte[] bytes;
        try
        {
            bytes = State.SaveRdl(StrictRdlMigration, out var warnings);
            if (warnings.Count > 0) _alert = new("RDL export warnings", string.Join(" | ", warnings));
        }
        catch (Reporting.Serialization.RdlMigrationException ex)
        {
            _alert = new("RDL export failed", ex.Message);
            return;
        }
        var fileName = (State.Report.Name ?? "report") + ".rdl";
        try { await Js.InvokeVoidAsync("omniViewer.download", fileName, "application/xml", bytes); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
    }
}
