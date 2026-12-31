using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Reporting.Parameters;
using Reporting.Layout;
using ParameterValue = Reporting.Parameters.ParameterValue;

namespace Reporting.Viewer.Blazor;

public partial class ViewerParameterPanel : IDisposable
{
    [Parameter, EditorRequired] public ReportViewerSource Source { get; set; } = default!;
    [Parameter] public Globalization.ReportMessages? Messages { get; set; }
    [Parameter] public bool Busy { get; set; }
    [Parameter] public IReadOnlyDictionary<string, object?>? AppliedValues { get; set; }
    [Parameter] public string? Error { get; set; }
    [Parameter] public EventCallback OnCancel { get; set; }
    [Parameter] public EventCallback<IReadOnlyDictionary<string, object?>> OnApply { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private ILogger<ViewerParameterPanel> Logger { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    private ElementReference _dialog;
    private Dictionary<string, object?> _startingValues = new(StringComparer.OrdinalIgnoreCase);
    private bool HasEditable => Source.Parameters.Any(Source.IsEditable);
    private IEnumerable<IGrouping<string, ReportParameter>> Groups => Source.Parameters
        .Where(p => Source.IsEditable(p) || !p.Hidden && Source.FixedValues.TryGetValue(p.Name, out var fixedValue) && fixedValue.ShowInDialog)
        .Select(p => Messages is null ? p : p.Localize(Messages))
        .GroupBy(p => Source.ParameterGroups.GetValueOrDefault(p.Name) ?? string.Empty);

    private ReportViewerSource? _previous;
    private readonly string _panelId = $"report-parameters-{Guid.NewGuid():N}";
    private Dictionary<string, string[]> _draft = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, IReadOnlyList<ParameterValue>> _options = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _resolution;
    private bool _loading;
    private bool _failed;
    private ViewerText _text = default!;
    private string Text(string key) => _text.Get(key);

    protected override void OnInitialized() => _text = new ViewerText(Services);

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;
        await using var module = await Js.InvokeAsync<IJSObjectReference>("import",
            "./_content/Reporting.Viewer.Blazor/ViewerParameterPanel.razor.js");
        await module.InvokeVoidAsync("openParameterDialog", _dialog);
    }

    protected override async Task OnParametersSetAsync()
    {
        if (ReferenceEquals(_previous, Source)) return;
        _previous = Source;
        _draft = new(StringComparer.OrdinalIgnoreCase);
        _options.Clear();
        _startingValues = AppliedValues is null ? Source.StartingValues() : Source.BindFixedValues(AppliedValues);
        foreach (var parameter in Source.Parameters)
        {
            _draft[parameter.Name] = ViewerParameterInput.Format(parameter, _startingValues.GetValueOrDefault(parameter.Name));
        }
        await RefreshAsync();
    }

    private static string[] ReadLines(string? value) =>
        (value ?? "").ReplaceLineEndings("\n").Split('\n');

    private IReadOnlyList<ParameterValue> OptionsFor(ReportParameter p) =>
        _options.TryGetValue(p.Name, out var options) ? options :
        p.AvailableValues is null && (Nullable.GetUnderlyingType(p.ValueType) ?? p.ValueType) == typeof(bool)
            ? [new("True"), new("False")] : [];

    private Task ChangeAsync(string name, string[] values)
    {
        if (_options.TryGetValue(name, out var domain))
        {
            var allowed = domain.Select(option => option.Value).ToHashSet(StringComparer.Ordinal);
            values = values.Where(allowed.Contains).ToArray();
        }
        if (_draft.TryGetValue(name, out var previous) && previous.SequenceEqual(values)) return Task.CompletedTask;
        _draft[name] = values;
        return _loading || Source.Parameters.Any(p =>
            string.Equals(p.AvailableValues?.DependsOn, name, StringComparison.OrdinalIgnoreCase))
            ? RefreshAsync() : Task.CompletedTask;
    }

    private bool TryCollect(Dictionary<string, string[]> draft, out Dictionary<string, object?> values)
    {
        values = Source.BindFixedValues(_startingValues);
        bool valid = true;
        foreach (var p in Source.Parameters.Where(Source.IsEditable))
        {
            values.Remove(p.Name);
            var raw = draft.GetValueOrDefault(p.Name) ?? [];
            if (!ViewerParameterInput.TryRead(p, raw, out var value)) valid = false;
            else if (value is DateTime date && _startingValues.GetValueOrDefault(p.Name) is DateTime original)
                values[p.Name] = DateTime.SpecifyKind(date, original.Kind);
            else if (value is not null || p.DefaultValueExpression is null) values[p.Name] = value;
        }
        return valid;
    }

    private async Task RefreshAsync()
    {
        _resolution?.Cancel();
        using var request = new CancellationTokenSource();
        _resolution = request;
        _loading = true;
        _failed = false;
        var source = Source;
        var draft = new Dictionary<string, string[]>(_draft, StringComparer.OrdinalIgnoreCase);
        var domains = new Dictionary<string, IReadOnlyList<ParameterValue>>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (ParameterDependencies.Check(source.Parameters, overrides: _startingValues) is { } problem)
            {
                throw new InvalidOperationException(problem);
            }
            var pending = source.Parameters.Where(p => source.IsEditable(p) && p.AvailableValues is not null).ToList();
            while (pending.Count > 0)
            {
                int index = pending.FindIndex(p => !pending.Any(other =>
                    string.Equals(other.Name, p.AvailableValues!.DependsOn, StringComparison.OrdinalIgnoreCase)));
                if (index < 0) throw new InvalidOperationException("Cyclic report parameter dependencies.");
                var p = pending[index];
                pending.RemoveAt(index);
                var domain = p.AvailableValues!;
                TryCollect(draft, out var values);
                if (domain.IsQuery && source.ResolveValuesAsync is null)
                    throw new InvalidOperationException("Query-backed parameters require an option resolver.");
                var resolved = domain.IsQuery
                    ? await source.ResolveValuesAsync!(domain, values, request.Token)
                    : domain.Values.ToArray();
                request.Token.ThrowIfCancellationRequested();
                domains[p.Name] = Messages is null ? resolved : resolved
                    .Select(option => option with { Label = p.OptionLabel(option, Messages) }).ToArray();
                var allowed = resolved.Select(option => option.Value).ToHashSet(StringComparer.Ordinal);
                draft[p.Name] = draft[p.Name].Where(allowed.Contains).ToArray();
            }
            _draft = draft;
            _options = domains;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!request.IsCancellationRequested)
            {
                Logger.LogWarning(ex, "Could not resolve report parameter values.");
                _failed = true;
            }
        }
        finally
        {
            if (ReferenceEquals(_resolution, request))
            {
                _resolution = null;
                _loading = false;
            }
        }
    }

    private Task ApplyAsync() => HasEditable && !Busy && !_loading && !_failed && TryCollect(_draft, out var values)
        ? OnApply.InvokeAsync(values) : Task.CompletedTask;

    public void Dispose() => _resolution?.Cancel();
}
