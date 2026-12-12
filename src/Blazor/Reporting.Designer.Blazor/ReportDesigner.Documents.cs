using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Features.Documents;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Serialization;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private IReportStorage? _storage;
    private bool _saving;
    private DocumentTab? _discard;
    private DocumentTab? _saveAs;
    private string _newName = "";
    private IReadOnlyList<string>? _library;
    private readonly CancellationTokenSource _documents = new();

    private async Task OnCloseTab(DocumentTab tab)
    {
        if (_saving || _exportingFormat is not null) return;
        if (tab == State.ActiveTab && !await FlushCodeAsync()) return;
        if (tab.IsDirty) _discard = tab;
        else await CloseDocumentAsync(tab);
    }

    private async Task CloseDocumentAsync(DocumentTab tab)
    {
        _discard = null;
        if (tab != State.ActiveTab || await LeaveDocumentAsync()) State.CloseTab(tab);
    }

    private void StartSaveAs()
    {
        _saveAs = State.ActiveTab;
        _newName = State.ActiveTab.FileName;
    }

    private Task OnSave() => SaveDocumentAsync(State.ActiveTab.FileName, false);

    private async Task SaveDocumentAsync(string name, bool saveAs)
    {
        if (_saving || (saveAs && _saveAs != State.ActiveTab)) return;
        var tab = State.ActiveTab;
        _saving = true;
        try
        {
            if (!await FlushCodeAsync() || State.ActiveTab != tab) return;
            name = name.Trim();
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(['/', '\\', ':']) >= 0 || name is "." or "..")
                throw new ArgumentException(T("Enter a valid file name."));
            var json = name.EndsWith(".repjson", StringComparison.OrdinalIgnoreCase);
            if (!json && !name.EndsWith(".repx", StringComparison.OrdinalIgnoreCase)) name += ".repx";
            var snapshot = State.BuildDefinition();
            var bytes = json ? new RepJsonSerializer(State.Components).SaveToBytes(snapshot)
                : new RepxSerializer(migrations: null, components: State.Components).SaveToBytes(snapshot);
            if (_storage is null)
                await Js.InvokeVoidAsync("omniViewer.download", name, json ? "application/json" : "application/xml", bytes);
            else
                await _storage.SaveAsync(name, bytes, saveAs || tab.StorageName != name, _documents.Token);
            if (OnSaved.HasDelegate) await OnSaved.InvokeAsync(bytes);
            if (!State.Tabs.Contains(tab)) return;
            tab.FileName = name;
            tab.StorageName = name;
            if (State.ActiveTab == tab && State.BuildDefinition() == snapshot) tab.IsDirty = false;
            _saveAs = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _saveAs = null;
            _alert = new("Save failed", ex.Message);
        }
        finally { _saving = false; }
    }

    private async Task OpenLibraryAsync()
    {
        if (_storage is null) return;
        try { _library = await _storage.ListAsync(_documents.Token); }
        catch (Exception ex) when (ex is not OperationCanceledException) { _alert = new("Could not open the file", ex.Message); }
    }

    private async Task LoadStoredAsync(string name)
    {
        if (_storage is null) return;
        _library = null;
        await ReadDocumentAsync(name, () => _storage.ReadAsync(name, _documents.Token), true);
    }

    private Task OnLoadFile(InputFileChangeEventArgs e) => ReadLocalAsync(e.File, false);
    private Task OnLoadRdlFile(InputFileChangeEventArgs e) => ReadLocalAsync(e.File, true);

    private Task ReadLocalAsync(IBrowserFile file, bool rdl) => ReadDocumentAsync(file.Name, async () =>
    {
        using var bytes = new MemoryStream();
        await using var stream = file.OpenReadStream(maxAllowedSize: 5 * 1024 * 1024);
        await stream.CopyToAsync(bytes, _documents.Token);
        return bytes.ToArray();
    }, false, rdl);

    private async Task ReadDocumentAsync(string name, Func<Task<byte[]>> read, bool stored, bool rdl = false)
    {
        try
        {
            var bytes = await read();
            var definition = rdl ? new RdlExporter { StrictMode = StrictRdlMigration }.LoadFromBytes(bytes)
                : name.EndsWith(".repjson", StringComparison.OrdinalIgnoreCase)
                    ? new RepJsonSerializer(State.Components).LoadFromBytes(bytes)
                    : new RepxSerializer(migrations: null, components: State.Components).LoadFromBytes(bytes);
            if (!await LeaveDocumentAsync()) return;
            var tab = State.OpenNewDocument(definition.Name);
            State.LoadDefinition(definition);
            tab.FileName = rdl ? Path.ChangeExtension(name, ".repx") : name;
            tab.StorageName = stored ? name : null;
            if (rdl && definition.Metadata.TryGetValue("ImportWarnings", out var warnings))
                _alert = new("RDL import warnings", warnings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _alert = new(rdl ? "RDL import failed" : "Could not open the file",
                T(rdl ? "Could not import {0}: {1}" : "Could not open {0}: {1}", name, ex.Message));
            Reporting.Designer.Blazor.Services.DesignerLog.RepxLoadFailed(Logger, ex);
        }
    }
}
