using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Features.Documents;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private DesignerDocumentManager _documents = default!;

    private async Task SuspendCodeAsync()
    {
        if (_codeEditor is { } editor && editor.Tab == State.ActiveTab)
            await editor.SuspendAsync();
    }

    private Task OnActivateTab(DocumentTab tab) => _documents.ActivateAsync(tab);

    private Task OnCloseTab(DocumentTab tab) =>
        !_output.IsBusy ? _documents.CloseAsync(tab) : Task.CompletedTask;

    private Task OnDiscardAsync(DocumentTab tab) =>
        !_output.IsBusy ? _documents.CloseAsync(tab, discard: true) : Task.CompletedTask;

    private Task DownloadDocumentAsync(string name, string type, byte[] bytes, CancellationToken token) =>
        Js.InvokeVoidAsync("omniViewer.download", token, name, type, bytes).AsTask();

    private async Task DownloadCopyAsync(string name)
    {
        try { await _documents.CopyAsync(name); }
        catch (Exception error) { _alert = new("Save failed", error.Message); }
    }

    private async Task SaveDocumentAsync(bool saveAs)
    {
        try
        {
            await _documents.SaveAsync(saveAs, bytes => OnSaved.InvokeAsync(bytes), T("Enter a valid file name."));
        }
        catch (Exception error)
        {
            _alert = new("Save failed", error.Message);
        }
    }

    private async Task OpenLibraryAsync()
    {
        try { await _documents.ShowLibraryAsync(); }
        catch (Exception error) { _alert = new("Could not open the file", error.Message); }
    }

    private Task LoadStoredAsync(string name) =>
        ReadDocumentAsync(name, false, () => _documents.OpenStoredAsync(name));

    private Task OnLoadFile(InputFileChangeEventArgs e) => ReadLocalAsync(e.File, false);
    private Task OnLoadRdlFile(InputFileChangeEventArgs e) => ReadLocalAsync(e.File, true);

    private Task ReadLocalAsync(IBrowserFile file, bool rdl) =>
        ReadDocumentAsync(file.Name, rdl, () => _documents.OpenAsync(file.Name, async token =>
        {
            using var bytes = new MemoryStream();
            await using var stream = file.OpenReadStream(5 * 1024 * 1024, token);
            await stream.CopyToAsync(bytes, token);
            return bytes.ToArray();
        }, rdl: rdl, strict: StrictRdlMigration));

    private async Task ReadDocumentAsync(string name, bool rdl, Func<Task<string?>> open)
    {
        try
        {
            if (await open() is { } warnings)
                _alert = new("RDL import warnings", warnings);
        }
        catch (Exception ex)
        {
            _alert = new(rdl ? "RDL import failed" : "Could not open the file",
                T(rdl ? "Could not import {0}: {1}" : "Could not open {0}: {1}", name, ex.Message));
            Reporting.Designer.Blazor.Services.DesignerLog.RepxLoadFailed(Logger, ex);
        }
    }
}
