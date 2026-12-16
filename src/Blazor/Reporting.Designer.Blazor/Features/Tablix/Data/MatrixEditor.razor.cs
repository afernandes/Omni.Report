using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Layout.Tabular;

namespace Reporting.Designer.Blazor.Features.Tablix.Data;

public partial class MatrixEditor : IDisposable
{
    [Parameter, EditorRequired] public ElementViewModel Owner { get; set; } = default!;
    [Parameter, EditorRequired] public DesignerState State { get; set; } = default!;
    [Parameter] public string? MasterSource { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }
    [Parameter] public EventCallback<TablixElement> OnApply { get; set; }
    [Parameter, EditorRequired] public Func<TablixElement, int, CancellationToken, Task<RenderedReport>> Preview { get; set; } = default!;

    private MatrixDraft _draft = default!;
    private readonly string _fieldsId = $"matrix-{Guid.NewGuid():N}";
    private int _master = 1;
    private LayoutPrimitiveGrid? _sample;
    private string? _error;
    private CancellationTokenSource? _run;
    private bool _disposed;
    private ElementReference _result;
    private bool _focusResult;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_focusResult || _sample is null) return;
        _focusResult = false;
        await _result.FocusAsync();
    }

    private IEnumerable<DesignerField> Fields => State.DataSources.FirstOrDefault(s =>
        string.Equals(s.Name, _draft.Source, StringComparison.OrdinalIgnoreCase))?.Fields ?? [];
    private IEnumerable<DesignerRelation> Relations => State.Relations.Where(r =>
        !string.IsNullOrWhiteSpace(MasterSource) &&
        string.Equals(r.ParentSource, MasterSource, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(r.ChildSource, _draft.Source, StringComparison.OrdinalIgnoreCase));
    private bool Unsupported => !_draft.Converting && !Owner.CanEditMatrixMeasures;
    private bool Bound(string path) => Owner.Bindings.IsBound(path);

    protected override void OnInitialized()
    {
        var source = State.Report.FindBand(DesignerBandKind.Detail)?.DataSetName ?? State.DataSources.FirstOrDefault()?.Name;
        _draft = new MatrixDraft((TablixElement)Owner.ToElement(), source);
    }

    private void ChangeSource(ChangeEventArgs args)
    {
        _draft.Source = args.Value?.ToString() ?? "";
        if (_draft.Relation.Length > 0 && !Relations.Any(r => r.Name == _draft.Relation))
            _draft.Relation = "";
        Invalidate();
    }

    private void AddField(DesignerField field, string target)
    {
        if (target == "value") _draft.AddValue(field.Name, field.Type is not (DesignerFieldType.Number or DesignerFieldType.Money));
        else _draft.AddGroup(target == "row", field.Name);
        Invalidate();
    }

    private void DropField(ChangeEventArgs args)
    {
        if (args.Value is not string value || value.Split('|', 2) is not [var target, var name] ||
            target is not ("row" or "column" or "value"))
        {
            return;
        }
        var field = Fields.FirstOrDefault(f => f.Name == name);
        if (field is not null) AddField(field, target);
    }

    private void Invalidate()
    {
        Cancel();
        _sample = null;
        _error = null;
    }

    private void Cancel()
    {
        var run = _run;
        _run = null;
        run?.Cancel();
    }

    private bool Validate()
    {
        _error = _draft.Problem(Relations);
        if (!Equals(_draft.Original, Owner.ToElement()) || Owner != State.SelectedElement || Owner.IsLocked)
            _error = "The table changed. Close and reopen the editor.";
        return _error is null && !Unsupported;
    }

    private async Task Apply()
    {
        if (!Validate()) return;
        if (_draft.Converting && !_draft.ConfirmReplacement)
        {
            _error = "Confirm the replacement of the current table.";
            return;
        }
        await OnApply.InvokeAsync(_draft.Build());
    }

    private async Task LoadSample()
    {
        Invalidate();
        if (!Validate()) return;
        if (_master is < 1 or > MatrixSampleSource.Limit && _draft.Relation.Length > 0)
        {
            _error = "Choose a master record from 1 to 50.";
            return;
        }
        using var run = new CancellationTokenSource();
        _run = run;
        try
        {
            var table = _draft.Build();
            await Task.Yield();
            run.Token.ThrowIfCancellationRequested();
            var report = await Preview(table, _master, run.Token);
            if (!_disposed && ReferenceEquals(_run, run))
            {
                _sample = LayoutPrimitiveGrid.Build(report);
                _focusResult = true;
            }
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (_disposed || !ReferenceEquals(_run, run)) return;
            _error = error is ArgumentOutOfRangeException { ParamName: "master" }
                ? "The selected master record does not exist."
                : "Cannot preview this matrix. Check the data, expressions and preview limits.";
        }
        finally
        {
            if (ReferenceEquals(_run, run)) _run = null;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Cancel();
    }
}
