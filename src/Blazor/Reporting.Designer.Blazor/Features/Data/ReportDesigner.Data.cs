using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    // Data source editor dialog state.
    private bool _analysisOpen;
    private bool _dsEditorOpen;
    private DesignerDataSource? _dsEditing;

    private ParameterEditorDialog _parameterEditor = default!;

    private void OnAddVariable()
    {
        var name = $"Var{State.Variables.Count + 1}";
        State.Variables.Add(new DesignerVariable(name));
    }

    private void OnRemoveVariable(DesignerVariable v) => State.Variables.Remove(v);

    private DesignerDataSource? _originalSource;
    private System.Collections.ObjectModel.ObservableCollection<DesignerRelation> _draftRelations = [];

    private void OnAddDataSource()
    {
        var index = 1;
        while (State.DataSources.Any(source => source.Name.Equals($"DataSource{index}", StringComparison.OrdinalIgnoreCase)))
            index++;
        BeginSourceEdit(null, new($"DataSource{index}", [new("Field1", DesignerFieldType.Text)]));
    }

    private void OnEditDataSource(DesignerDataSource ds)
        => BeginSourceEdit(ds, DesignerDataSource.FromDefinition(ds.ToDefinition()));

    private void BeginSourceEdit(DesignerDataSource? original, DesignerDataSource draft)
    {
        _originalSource = original;
        _dsEditing = draft;
        _draftRelations = new(State.Relations.Select(link => link.Clone()));
        _dsEditorOpen = true;
    }

    private void OnDataSourceApplied(DesignerDataSource ds)
    {
        if (_originalSource is { } previous && previous.Name != ds.Name)
        {
            foreach (var link in _draftRelations)
            {
                if (link.ParentSource == previous.Name) link.ParentSource = ds.Name;
                if (link.ChildSource == previous.Name) link.ChildSource = ds.Name;
            }
        }
        State.History.Push(new SourceChangeCommand(State.DataSources, _originalSource, ds, State.Relations, [.. _draftRelations]));
    }

    private void OnDataSourceDeleted(DesignerDataSource ds)
    {
        if (_originalSource is not { } previous) return;
        var links = State.Relations.Where(link => link.ParentSource != previous.Name && link.ChildSource != previous.Name);
        State.History.Push(new SourceChangeCommand(State.DataSources, previous, null, State.Relations, links.ToArray()));
    }
}
