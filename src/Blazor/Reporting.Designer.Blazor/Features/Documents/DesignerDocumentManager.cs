using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Documents;

/// <summary>Owns document operations for one Designer. State remains the public source of tabs and selection.</summary>
internal sealed class DesignerDocumentManager : IDisposable
{
    private readonly DesignerState _state;
    private readonly DocumentFiles _files;
    private readonly Func<Task<bool>> _flush;
    private readonly DocumentNavigation _navigation;
    private readonly CancellationTokenSource _lifetime = new();
    private DocumentTab _active;
    private ReportDefinitionViewModel _report;
    private ReportDefinitionViewModel? _discardReport;
    private bool _disposed;

    public DesignerDocumentManager(DesignerState state, DocumentFiles files, Func<Task<bool>> flush, Func<Task> suspend)
    {
        _state = state;
        _files = files;
        _flush = flush;
        _navigation = new(state, flush, suspend);
        Children = new(state, _navigation);
        _active = state.ActiveTab;
        _report = state.Report;
        state.Changed += ObserveDocument;
    }

    public event Action? ActiveDocumentChanged;
    public SubreportTabs Children { get; }
    public bool HasLibrary => _files.HasLibrary;
    public bool IsSaving { get; private set; }
    public DocumentTab? Closing { get; private set; }
    public string? SaveAsName { get; set; }
    public ReportDefinition? Schema { get; private set; }
    public IReadOnlyList<string>? Library { get; private set; }

    private void ObserveDocument()
    {
        if (_active == _state.ActiveTab && _report == _state.Report) return;
        _active = _state.ActiveTab;
        _report = _state.Report;
        _navigation.Cancel();
        CancelDiscard();
        CancelCreation();
        CloseLibrary();
        SaveAsName = null;
        Children.Prune();
        ActiveDocumentChanged?.Invoke();
    }

    public Task ActivateAsync(DocumentTab tab) => _navigation.RunAsync(async token =>
    {
        if (tab != _active && _state.Tabs.Contains(tab) && await _navigation.LeaveAsync(token))
            _navigation.Activate(tab, token);
    });

    public void CancelDiscard()
    {
        Closing = null;
        _discardReport = null;
    }

    public Task CloseAsync(DocumentTab tab, bool discard = false)
    {
        if (IsSaving || _state.Tabs.Count <= 1 || !_state.Tabs.Contains(tab)) return Task.CompletedTask;
        if (discard && (Closing != tab || _discardReport != tab.Report)) return Task.CompletedTask;
        CancelDiscard();
        var report = tab.Report;
        return _navigation.RunAsync(async token =>
        {
            if (tab == _active && !await _flush()) return;
            token.ThrowIfCancellationRequested();
            if (tab.Report != report || !_state.Tabs.Contains(tab)) return;
            if (!discard && tab.IsDirty)
            {
                Closing = tab;
                _discardReport = report;
                return;
            }
            if (tab == _active) await _navigation.SuspendAsync(token);
            _state.CloseTab(tab);
            Children.Prune();
        });
    }

    public Task BeginCreationAsync() => _navigation.RunAsync(async token =>
    {
        if (await _flush() && !token.IsCancellationRequested) Schema = _state.BuildDefinition();
    });

    public void CancelCreation() => Schema = null;

    public Task CreateAsync(ReportDefinition definition) => _navigation.RunAsync(async token =>
    {
        var schema = Schema;
        if (schema is null || !await _navigation.LeaveAsync(token) || !ReferenceEquals(Schema, schema)) return;
        var tab = _state.PrepareTab(definition);
        tab.PreviewDataRegistry = _active.PreviewDataRegistry;
        foreach (var parameter in definition.Parameters)
        {
            if (_active.ParameterValues.TryGetValue(parameter.Name, out var value))
                tab.ParameterValues[parameter.Name] = value;
        }
        tab.IsDirty = true;
        _navigation.Open(tab, token);
    });

    public void CloseLibrary() => Library = null;

    public Task ShowLibraryAsync() => _navigation.RunAsync(async token =>
    {
        var names = await _files.ListAsync(token);
        if (!token.IsCancellationRequested) Library = names;
    });

    public Task<string?> OpenStoredAsync(string name)
    {
        CloseLibrary();
        return OpenAsync(name, token => _files.ReadAsync(name, token), stored: true);
    }

    public async Task<string?> OpenAsync(string name, Func<CancellationToken, Task<byte[]>> read,
        bool stored = false, bool rdl = false, bool strict = false)
    {
        string? warnings = null;
        await _navigation.RunAsync(async token =>
        {
            var bytes = await read(token);
            token.ThrowIfCancellationRequested();
            var definition = _files.Decode(name, bytes, rdl, strict);
            if (!await _navigation.LeaveAsync(token)) return;
            var tab = _state.PrepareTab(definition);
            tab.FileName = rdl ? Path.ChangeExtension(name, ".omnireport") : name;
            tab.StorageName = stored ? name : null;
            _navigation.Open(tab, token);
            if (rdl) definition.Metadata.TryGetValue("ImportWarnings", out warnings);
        });
        return warnings;
    }

    public void BeginSaveAs()
    {
        if (!IsSaving) SaveAsName = _active.FileName;
    }

    public async Task SaveAsync(bool saveAs, Func<byte[], Task> saved, string invalidNameMessage)
    {
        if (_disposed || IsSaving || (saveAs && SaveAsName is null)) return;
        var tab = _active;
        var report = _report;
        var token = _lifetime.Token;
        IsSaving = true;
        try
        {
            if (!await _flush() || token.IsCancellationRequested || _active != tab || _report != report) return;
            if (saveAs && SaveAsName is null) return;
            var name = DocumentFiles.NormalizeName(saveAs ? SaveAsName! : tab.FileName)
                ?? throw new ArgumentException(invalidNameMessage);
            var snapshot = tab.BuildDefinition();
            var content = await _files.WriteAsync(name, snapshot, saveAs || tab.StorageName != name, token);
            if (token.IsCancellationRequested) return;
            await saved(content);

            // Switching tabs does not revoke a completed write. Replacing the report does.
            if (token.IsCancellationRequested || !_state.Tabs.Contains(tab) || tab.Report != report) return;
            tab.StorageName = name;
            tab.FileName = name;
            if (tab.BuildDefinition() == snapshot) tab.IsDirty = false;
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        finally
        {
            SaveAsName = null;
            IsSaving = false;
        }
    }

    public async Task CopyAsync(string name)
    {
        var tab = _active;
        var report = _report;
        var token = _lifetime.Token;
        if (await _flush() && !token.IsCancellationRequested && tab == _active && report == _report)
            await _files.CopyAsync(name, tab.BuildDefinition(), token);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _state.Changed -= ObserveDocument;
        _navigation.Dispose();
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
