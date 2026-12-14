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
        () => Services.GetService<IDesignerPrintService>() ?? new BrowserPrintService(Js),
        DownloadDocumentAsync,
        Logger)
    {
        Changed = StateHasChanged,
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
        return _output.ExportAsync(descriptor, refresh);
    }

    private Task OnPrint() => _output.RequestPrintAsync(refresh: false);
}
