using Reporting.Serialization;
using Reporting.Components;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.Features.Commands;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Output;
using Reporting.Printing;
namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    /// <summary>Single generic export handler — receives the descriptor the user clicked
    /// and routes to <c>IReportExporter.Export</c>. No hardcoded format list: registering
    /// a new exporter in DI automatically gets a working button + working handler.</summary>
    // Format being exported right now (null = idle). While set, the preview's export and print buttons stay disabled:
    // a click during an export used to be dropped without any sign.
    private string? _exportingFormat;
    // Last preview/export failure, shown to the author until dismissed — it used to reach only the server's stderr.
    private Reporting.Designer.Blazor.Services.DesignerAlert? _alert;

    private void DismissAlert() => _alert = null;

    // The preview toolbar's export: the document on screen is the one prepared, so it is exported as is.
    private async Task OnExport(Reporting.Designer.Blazor.Services.ExporterDescriptor descriptor)
    {
        if (_previewPrepared is null || descriptor is null || !TryBeginExport(descriptor))
        {
            return;
        }
        try
        {
            await ExportPreparedAsync(descriptor);
        }
        finally
        {
            EndExport();
        }
    }

    // Menu and palette exports start from the canvas, so the report is prepared first. The busy state is taken
    // BEFORE preparing — a second request cannot start a competing preview — and only a document this request
    // prepared is exported: a failed or cancelled preparation must not export the previous preview.
    private async Task ExportFromMenuAsync(Reporting.Designer.Blazor.Services.ExporterDescriptor descriptor)
    {
        if (!TryBeginExport(descriptor))
        {
            return;
        }
        try
        {
            if (await PreviewAsync())
            {
                await ExportPreparedAsync(descriptor);
            }
        }
        finally
        {
            EndExport();
        }
    }

    private bool TryBeginExport(Reporting.Designer.Blazor.Services.ExporterDescriptor descriptor)
    {
        if (_exportingFormat is not null)
        {
            return false;
        }
        _exportingFormat = descriptor.Format;
        _alert = null;
        StateHasChanged();
        return true;
    }

    private void EndExport()
    {
        _exportingFormat = null;
        StateHasChanged();
    }

    private async Task ExportPreparedAsync(Reporting.Designer.Blazor.Services.ExporterDescriptor descriptor)
    {
        _outputError = null;
        var document = _previewPrepared ?? throw new InvalidOperationException("The preview is unavailable.");
        // Named after the prepared document, fixed before the exporter runs: the author can switch tabs meanwhile,
        // and one report's bytes must not be saved under another report's name.
        var fileName = SafeFileName(_previewReportName ?? string.Empty) + descriptor.FileExtension;
        try
        {
            // The current browser download helper takes the encoded file as a byte array.
            using var ms = new MemoryStream();
            await descriptor.Exporter.ExportAsync(document, ms);
            await TriggerDownload(fileName, descriptor.ContentType, ms.ToArray());
        }
        catch (Exception ex)
        {
            // An exporter is host-pluggable code: whatever it throws becomes a message the author can act on, rather
            // than an unhandled exception that would tear down the circuit. The Designer passes no cancellation
            // token, so a cancellation here (an exporter's own timeout) is a failure too.
            _outputError = ex.Message;
            if (_problemsOpen) await AnalyzeAsync();
            _alert = new("Export failed", T("Could not export to {0}: {1}", descriptor.Label, ex.Message));
            Reporting.Designer.Blazor.Services.DesignerLog.ExportFailed(Logger, descriptor.Format, ex);
        }
    }

    /// <summary>Snapshot of registered exporters at component init time. The list comes
    /// from <see cref="Reporting.Designer.Blazor.Services.IExporterRegistry"/>; resolving
    /// once at OnInitialized keeps the toolbar layout stable across renders.</summary>
    private IReadOnlyList<Reporting.Designer.Blazor.Services.ExporterDescriptor> _exporterDescriptors
        = Array.Empty<Reporting.Designer.Blazor.Services.ExporterDescriptor>();

    /// <summary>Opens the print configuration dialog. The actual printing happens in
    /// <see cref="OnPrintConfirmed"/> after the user clicks Imprimir there. We require a
    /// fresh paginate first — without it the preview pages list is empty and there's
    /// nothing to print.</summary>
    private async Task OnPrint()
    {
        if (_previewPrepared is null)
        {
            // Auto-trigger a preview so the user can come straight from the canvas
            // without having to hit Preview first. Matches Crystal/SSRS Viewer UX where
            // "Print" implicitly runs the report.
            if (!await PaginateAndRenderAsync() || _previewPrepared is null)
            {
                return; // pagination failed
            }
        }
        _printDialogOpen = true;
    }

    /// <summary>Fires when the PrintDialog raises OnPrint. Resolves the print service
    /// from DI (falling back to <see cref="Reporting.Designer.Blazor.Services.BrowserPrintService"/> when no override was
    /// registered) and hands off the request. The dialog handles its own close on
    /// success — we only surface the error path here.</summary>
    private async Task OnPrintConfirmed(Reporting.Designer.Blazor.Services.PrintRequest request)
    {
        if (_previewPrepared is null)
        {
            return;
        }
        // Resolve the print service. DI override (NativePrinterAdapter on MAUI) takes
        // precedence; otherwise we instantiate the universal BrowserPrintService here
        // so hosts that didn't register anything still get working "print via browser"
        // behavior. Zero-config success path.
        var service = Services.GetService(typeof(Reporting.Designer.Blazor.Services.IDesignerPrintService))
                      as Reporting.Designer.Blazor.Services.IDesignerPrintService
                   ?? new Reporting.Designer.Blazor.Services.BrowserPrintService(Js);

        try
        {
            await service.PrintPreparedAsync(_previewPrepared, request);
        }
        catch (Exception ex)
        {
            // Errors surface in the dialog (it catches and shows the message). Log
            // server-side so support can correlate.
            Reporting.Designer.Blazor.Services.DesignerLog.PrintFailed(Logger, ex);
            throw;
        }
    }

    private async Task TriggerDownload(string fileName, string mimeType, byte[] bytes)
    {
        try { await Js.InvokeVoidAsync("omniViewer.download", fileName, mimeType, bytes); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
    }

    private static string SafeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "report";
        }
        foreach (var c in System.IO.Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name;
    }
}
