using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Expressions.Scripting;
using System.Text.Json;

namespace Reporting.Designer.Blazor.Components;

public partial class ReportCodeWorkspace
{
    [Parameter, EditorRequired] public DocumentTab Tab { get; set; } = default!;
    [Parameter] public IReadOnlyList<IReportScriptProvider> Providers { get; set; } = [];
    [Parameter] public bool Active { get; set; } = true;
    [Parameter] public string Theme { get; set; } = "light";
    private readonly CancellationTokenSource _lifetime = new();
    private EquatableArray<ReportScript>? _known;
    private readonly List<(string Name, int Line, int Column)> _symbols = [];
    private IReadOnlyList<ScriptDiagnostic> _issues = [];
    private List<int> _documents = [];
    private bool _toolsOpen;
    private int _fontSize = 13;
    private MonacoEditor? _editor;

    private async Task ResizeFontAsync(int delta)
    {
        _fontSize = Math.Clamp(_fontSize + delta, 10, 28);
        if (_editor is not null) await _editor.SetFontSizeAsync(_fontSize);
    }

    private IScriptEditorSession? _session;
    private int _nameRevision;
    private bool _wasActive;
    private ReportDefinitionViewModel? _owner;
    private int _generation;
    private int _editorKey;
    private int _newProvider;
    private string _status = "Starting language service…";
    private EquatableArray<ReportScript> Stored => Tab.Report.Scripts;
    private IReadOnlyList<ReportScript> Modules => Stored.Count == 0 && Providers.FirstOrDefault() is { } p
        ? [new ReportScript("Main", p.LanguageId, string.Empty, p.Version)] : Stored;
    private int Index => Math.Clamp(Tab.ScriptIndex, 0, Math.Max(Modules.Count - 1, 0));
    private int Document => _documents.IndexOf(Index);
    private ReportScript? Current => Modules.ElementAtOrDefault(Index);
    private IReportScriptProvider? Provider => Providers.FirstOrDefault(p => Current is { } m && p.LanguageId == m.LanguageId && p.Version == m.Version);

    protected override async Task OnParametersSetAsync()
    {
        bool modelChanged = !_known.HasValue || !_known.Value.Equals(Stored);
        bool viewChanged = Active != _wasActive;
        if (!modelChanged && !viewChanged)
        {
            return;
        }
        _wasActive = Active;
        _owner = Tab.Report;
        if (modelChanged)
        {
            _known = Stored;
            ++_editorKey;
            _issues = [];
        }
        if (Active)
        {
            await StartSessionAsync();
        }
        else
        {
            await SuspendAsync();
        }
    }

    private void Commit(IEnumerable<ReportScript> scripts, string description)
    {
        var report = Tab.Report;
        var next = EquatableArray.From(scripts);
        if (report.Scripts.Equals(next))
        {
            return;
        }
        _known = next;
        Tab.History.Push(new ChangePropertyCommand<EquatableArray<ReportScript>>(description,
            () => report.Scripts, value => report.Scripts = value, next));
    }

    private async Task ChangeSourceAsync(int revision, string source)
    {
        if (revision != _editorKey || !ReferenceEquals(Tab.Report, _owner) || _lifetime.IsCancellationRequested ||
            Current is not { } script || Provider is null || script.Source == source)
        {
            return;
        }
        var modules = Modules.ToArray();
        modules[Index] = script with { Source = source };
        Commit(modules, "Edit report code");
        _issues = [];
        if (_session is { } session && Document >= 0)
        {
            try
            {
                await session.UpdateAsync(Document, source, _lifetime.Token);
                _status = "Language service connected";
                await RefreshSymbolsAsync();
            }
            catch (Exception) when (!_lifetime.IsCancellationRequested)
            {
                _status = "Language service unavailable. Syntax validation is available.";
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        }
    }

    public async Task<bool> FlushAsync()
    {
        if (_editor is null)
        {
            return true;
        }
        try
        {
            var position = await _editor.FlushScriptAsync();
            if (position is { Length: 2 })
            {
                Tab.ScriptLine = position[0];
                Tab.ScriptColumn = position[1];
            }
            return true;
        }
        catch (JSException)
        {
            _status = "Could not synchronize the code editor.";
            StateHasChanged();
            return false;
        }
    }

    private async Task AddModuleAsync()
    {
        if (!await FlushAsync())
        {
            return;
        }
        var p = Providers[_newProvider];
        var modules = Stored.ToList();
        modules.Add(new(ReportScript.NextName(modules), p.LanguageId, string.Empty, p.Version));
        Commit(modules, "Add script module");
        await ActivateAsync(modules.Count - 1, 1, 1);
    }

    private async Task RemoveModuleAsync()
    {
        if (Stored.Count == 0 || !await FlushAsync())
        {
            return;
        }
        Commit(Stored.Where((_, i) => i != Index), "Remove script module");
        if (Modules.Count > 0)
        {
            await ActivateAsync(Index, 1, 1);
        }
        else
        {
            await SuspendAsync();
        }
    }

    private void RenameModule(ChangeEventArgs args)
    {
        string name = args.Value?.ToString()?.Trim() ?? string.Empty;
        if (Current is not { } script || name == script.Name)
        {
            return;
        }
        if (name.Length == 0 || Stored.Where((_, i) => i != Index).Any(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            ++_nameRevision;
            _status = "Enter a unique module name.";
            return;
        }
        var modules = Stored.ToArray();
        modules[Index] = script with { Name = name };
        Commit(modules, "Rename script module");
    }

    private async Task SelectModuleAsync(ChangeEventArgs args)
    {
        if (int.TryParse(args.Value?.ToString(), out var index) && await FlushAsync())
        {
            await ActivateAsync(index, 1, 1);
        }
    }

    public async Task ActivateAsync(int index, int line, int column)
    {
        if ((uint)index >= (uint)Modules.Count)
        {
            return;
        }
        Tab.ScriptIndex = index;
        Tab.ScriptLine = line;
        Tab.ScriptColumn = column;
        _issues = [];
        ++_editorKey;
        if (Active)
        {
            await StartSessionAsync();
        }
        StateHasChanged();
    }

    private async Task NavigateAsync((int Document, int Line, int Column) target)
    {
        if ((uint)target.Document >= (uint)_documents.Count || !await FlushAsync())
        {
            return;
        }
        int index = _documents[target.Document];
        if (index == Index)
        {
            await JumpAsync(target.Line, target.Column);
        }
        else
        {
            await ActivateAsync(index, target.Line, target.Column);
        }
    }

    private Task JumpAsync(int line, int column) => _editor?.RevealAsync(line, column) ?? Task.CompletedTask;

    private Task SelectFunctionAsync(ChangeEventArgs args) =>
        int.TryParse(args.Value?.ToString(), out int i) && (uint)i < (uint)_symbols.Count
            ? JumpAsync(_symbols[i].Line, _symbols[i].Column) : Task.CompletedTask;

    private async Task RefreshSymbolsAsync()
    {
        var session = _session;
        int document = Document;
        if (session is null || document < 0)
        {
            return;
        }
        var symbols = await session.QueryAsync(ScriptEditorQuery.Symbols, document, 0, 0, _lifetime.Token);
        if (session != _session || document != Document)
        {
            return;
        }
        _symbols.Clear();
        if (symbols is not { ValueKind: JsonValueKind.Array } entries)
        {
            return;
        }
        foreach (var symbol in entries.EnumerateArray())
        {
            if (symbol.GetProperty("kind").GetInt32() != 12)
            {
                continue;
            }
            var location = symbol.GetProperty("selectionRange").GetProperty("start");
            _symbols.Add((symbol.GetProperty("name").GetString() ?? "", location.GetProperty("line").GetInt32() + 1,
                location.GetProperty("character").GetInt32() + 1));
        }
    }

    private async Task ValidateAsync()
    {
        if (!await FlushAsync() || Provider is not { } p || Current is not { } m)
        {
            return;
        }
        var error = p.Validate(m.Source);
        _issues = error is null ? [] : [error];
        _status = error is null ? "Syntax is valid." : "Syntax error";
    }

    private async Task StartSessionAsync()
    {
        _symbols.Clear();
        int generation = ++_generation;
        await CloseSessionAsync();
        if (generation != _generation)
        {
            return;
        }
        var provider = Provider;
        _documents = provider is null ? [] : Modules.Select((module, index) => (module, index)).Where(pair =>
            pair.module.LanguageId == provider.LanguageId && pair.module.Version == provider.Version).Select(pair => pair.index).ToList();
        _status = provider is null ? "No provider for this block version. Source is read-only." : "Language service unavailable. Syntax validation is available.";
        if (provider?.HasLanguageService != true)
        {
            return;
        }
        _status = "Starting language service…";
        try
        {
            var session = await provider.OpenEditorAsync(_documents.Select(i => Modules[i].Source).ToArray(), _lifetime.Token);
            if (generation != _generation || _lifetime.IsCancellationRequested)
            {
                await session.DisposeAsync();
                return;
            }
            _session = session;
            session.DiagnosticsChanged += RefreshDiagnostics;
            _status = "Language service connected";
            RefreshDiagnostics(Document);
            await RefreshSymbolsAsync();
        }
        catch (Exception) when (generation != _generation || _lifetime.IsCancellationRequested) { }
        catch (Exception)
        {
            _status = "Language service unavailable. Syntax validation is available.";
        }
    }

    private void RefreshDiagnostics(int document) => _ = InvokeAsync(async () =>
    {
        if (!_lifetime.IsCancellationRequested && document == Document && _editor is not null)
        {
            var diagnostics = await _editor.RefreshScriptMarkersAsync();
            if (diagnostics is { ValueKind: System.Text.Json.JsonValueKind.Array } entries)
            {
                _issues = entries.EnumerateArray().Take(100).Select(item =>
                {
                    var start = item.GetProperty("range").GetProperty("start");
                    return new ScriptDiagnostic(item.GetProperty("message").GetString() ?? string.Empty,
                        start.GetProperty("line").GetInt32() + 1, start.GetProperty("character").GetInt32() + 1);
                }).ToArray();
                StateHasChanged();
            }
        }
    });

    private async Task CloseSessionAsync()
    {
        var session = _session;
        _session = null;
        if (session is not null)
        {
            session.DiagnosticsChanged -= RefreshDiagnostics;
            await session.DisposeAsync();
        }
    }

    public Task SuspendAsync()
    {
        ++_generation;
        return CloseSessionAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _lifetime.CancelAsync();
        await SuspendAsync();
        _lifetime.Dispose();
    }
}
