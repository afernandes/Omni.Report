using Microsoft.AspNetCore.Components;
using Reporting.Data;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Expressions;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Components;

public partial class AnalysisDialog
{
    [Parameter, EditorRequired] public DesignerState State { get; set; } = default!;
    [Parameter] public ExpressionFunctionRegistry? Functions { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }

    private readonly List<AnalysisColumn> _columns = [];
    private DesignerDataSource? _source;
    private string[] _fields = [];
    private string _name = "";
    private string? _error;
    private int _index;
    private bool _fx;
    private AnalysisColumn? Current => _columns.ElementAtOrDefault(_index);

    private ReportDefinition _definition = default!;
    private TablixElement[] _matrices = [];
    private MatrixAnalysis? _matrix;
    private bool _rectangular;
    private int? _groupColumn;
    private int KeyCount => _rectangular && _matrix is not null ? _matrix.RowWidth : _columns.Count;

    protected override void OnInitialized()
    {
        _definition = State.BuildDefinition();
        _matrices = MatrixAnalysis.Candidates(_definition).ToArray();
        var existing = _definition.Analysis;
        var id = existing?.MatrixId ?? (_matrices.Length == 1 ? _matrices[0].Id : null);
        SelectRegion(id);
        if (existing is null || _source is null) return;
        _name = existing.Name;
        if (existing.MatrixId != _matrix?.Matrix.Id) return;
        _rectangular = existing.Rectangular;
        if (existing.Columns.Select(c => c.Expression).SequenceEqual(_columns.Select(c => c.Expression)) || _matrix is null)
        {
            _columns.Clear();
            _columns.AddRange(existing.Columns);
            _groupColumn = existing.GroupColumn;
        }
    }

    private void SelectRegion(string? id)
    {
        Select(0);
        _source = null;
        _matrix = null;
        _rectangular = false;
        _groupColumn = null;
        _columns.Clear();
        var source = _definition.Detail.DataSetName;
        if (_matrices.Length != 0)
        {
            if (string.IsNullOrEmpty(id)) return;
            try
            {
                _matrix = MatrixAnalysis.Resolve(_definition, id);
                source = _matrix.Source;
                _columns.AddRange(_matrix.Project(source, false).Columns);
            }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException)
            {
                _error = T("Check the matrix source and its master relation.");
                return;
            }
        }
        else if (State.DataSources.Count != 1)
        {
            return;
        }
        _source = State.DataSources.FirstOrDefault(s => s.Name == source);
        if (_source is null) return;
        _fields = _source.Fields.Select(f => f.Name).Concat(_source.CalculatedFields.Select(f => f.Name)).ToArray();
        _name = _matrix?.Matrix.Name ?? _source.Name;
    }

    private void ChangeShape(ChangeEventArgs args)
    {
        _rectangular = Value(args) == "wide";
        if (_groupColumn >= KeyCount) _groupColumn = null;
    }

    private static string Value(ChangeEventArgs args) => args.Value?.ToString()?.Trim() ?? "";
    private bool Selected(string field) => _columns.Any(c => c.Expression == $"Fields.{field}");

    private void Add(string? field)
    {
        _columns.Add(field is null ? new AnalysisColumn("", "") : new AnalysisColumn(field, $"Fields.{field}"));
        Select(_columns.Count - 1);
    }

    private void Select(int index)
    {
        _index = index;
        _error = null;
    }

    private void Update(AnalysisColumn column)
    {
        _columns[_index] = column;
        _error = null;
    }

    private void ApplyExpression(string expression)
    {
        Update(Current! with { Expression = expression.Trim().TrimStart('=') });
        _fx = false;
    }

    private void Move(int index, int delta)
    {
        var target = index + delta;
        (_columns[index], _columns[target]) = (_columns[target], _columns[index]);
        if (_groupColumn == index) _groupColumn = target;
        else if (_groupColumn == target) _groupColumn = index;
        Select(target);
    }

    private void Remove(int index)
    {
        if (_groupColumn == index) _groupColumn = null;
        else if (_groupColumn > index) _groupColumn--;
        _columns.RemoveAt(index);
        Select(Math.Max(0, Math.Min(_columns.Count - 1, index)));
    }

    private async Task Apply()
    {
        var projection = new AnalysisProjection(_name.Trim(), _source!.Name, new(_columns.ToArray()))
        {
            MatrixId = _matrix?.Matrix.Id,
            Rectangular = _rectangular,
            GroupColumn = _groupColumn
        };
        try
        {
            new Reporting.Layout.ReportPaginator().ValidateAnalysis(State.BuildDefinition() with { Analysis = projection });
        }
        catch (Exception error) when (error is ArgumentException or ExpressionParseException)
        {
            _error = T("Check the projection name, column titles and expressions.");
            return;
        }
        catch (InvalidOperationException)
        {
            _error = T("Use one detail source and expressions independent of pages, other regions and report items.");
            return;
        }
        await Save(projection);
    }

    private async Task Save(AnalysisProjection? projection)
    {
        var report = State.Report;
        if (report.Analysis != projection)
        {
            State.History.Push(new ChangePropertyCommand<AnalysisProjection?>(T("Data for analysis"),
                () => report.Analysis, value => report.Analysis = value, projection));
        }
        await OnClose.InvokeAsync();
    }
}
