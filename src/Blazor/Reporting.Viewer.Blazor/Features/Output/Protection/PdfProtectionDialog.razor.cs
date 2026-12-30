using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Output.Pdf;

namespace Reporting.Viewer.Blazor;

public partial class PdfProtectionDialog : IDisposable
{
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Parameter] public EventCallback OnCancel { get; set; }

    private readonly string _id = $"pdf-{Guid.NewGuid():N}";
    private ElementReference _dialog;
    private ViewerText _text = default!;
    private TaskCompletionSource<bool>? _pending;
    private PdfPermissions _permissions = new();
    private PdfPrintingPermission Printing
    {
        get => _permissions.Printing;
        set => _permissions = _permissions with { Printing = value };
    }

    private bool _locked, _open, _busy;
    private string _name = "";
    private string _status = "";

    protected override void OnInitialized() => _text = new ViewerText(Services);
    private string T(string key) => _text.Get(key);

    internal async Task<bool> ConfirmAsync(PdfExportingEventArgs pdf, PdfPermissions defaults, PdfProtectionPrompt prompt)
    {
        if (_pending is not null) throw new InvalidOperationException("A download is already pending.");
        _permissions = pdf.Options.PreviewPermissions(defaults);
        _locked = !prompt.AllowPermissionChanges;
        _name = pdf.FileName;
        _open = true;
        _busy = false;
        var pending = _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = pdf.CancellationToken.Register(() => pending.TrySetResult(false));
        StateHasChanged();
        if (!await pending.Task) return false;
        var observer = pdf.Options.Progress;
        pdf.Options.Protection(p => p.Printing(_permissions.Printing)
            .AllowCopy(_permissions.AllowCopy).AllowModify(_permissions.AllowModify)
            .AllowAnnotations(_permissions.AllowAnnotations).AllowAssembly(_permissions.AllowAssembly)
            .AllowFormFilling(_permissions.AllowFormFilling))
            .ProtectionProgress(new PdfDialogProgress(observer, new Progress<PdfProtectionStage>(stage =>
            {
                if (_pending != pending) return;
                _status = stage switch
                {
                    PdfProtectionStage.Authorizing => "Authorizing download…",
                    PdfProtectionStage.Waiting => "Waiting for a slot…",
                    PdfProtectionStage.Rendering => "Generating PDF…",
                    PdfProtectionStage.Protecting => "Protecting PDF…",
                    PdfProtectionStage.Verifying => "Checking PDF…",
                    _ => "Delivering PDF…"
                };
                StateHasChanged();
            })));
        return true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_open || _pending is not { } pending) return;
        _open = false;
        try { await Js.InvokeVoidAsync("omniViewer.openExportDialog", _dialog); }
        catch (Exception error) when (error is JSException or InvalidOperationException or OperationCanceledException)
        {
            pending.TrySetException(error);
        }
    }

    private void Confirm()
    {
        _busy = true;
        _status = "Authorizing download…";
        _pending?.TrySetResult(true);
    }

    private Task CancelAsync()
    {
        if (_busy) return OnCancel.InvokeAsync();
        _pending?.TrySetResult(false);
        return Task.CompletedTask;
    }

    public void Finish()
    {
        if (_pending is null) return;
        Reset();
        StateHasChanged();
    }

    public void Dispose() => Reset();

    private void Reset()
    {
        _pending?.TrySetResult(false);
        _pending = null;
        _open = false;
    }
}
