using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    // Data source editor dialog state.
    private bool _dsEditorOpen;
    private DesignerDataSource? _dsEditing;

    private ParameterEditorDialog _parameterEditor = default!;

    private void OnAddVariable()
    {
        var name = $"Var{State.Variables.Count + 1}";
        State.Variables.Add(new DesignerVariable(name));
    }

    private void OnRemoveVariable(DesignerVariable v) => State.Variables.Remove(v);

    private void OnAddDataSource()
    {
        // Create a blank source with one starter field, then immediately open the editor so
        // the user can rename / add fields / paste JSON. Avoids the previous "ghost source
        // with Id/Name/Value the user can't tell apart" UX.
        var name = $"DataSource{State.DataSources.Count + 1}";
        var ds = new DesignerDataSource(name, new[] { new DesignerField("Campo1", DesignerFieldType.Text) });
        State.DataSources.Add(ds);
        OnEditDataSource(ds);
    }

    private void OnEditDataSource(DesignerDataSource ds)
    {
        _dsEditing = ds;
        _dsEditorOpen = true;
    }

    private void OnDataSourceApplied(DesignerDataSource ds)
    {
        // Source was mutated in-place by the dialog (Name / Fields). All bindings that
        // observe the catalog (DataSourcesTree, ExpressionEditor autocomplete, status bar)
        // re-render via the Notifying.Changed event raised on field assignment.
        StateHasChanged();
    }

    private void OnDataSourceDeleted(DesignerDataSource ds)
    {
        State.DataSources.Remove(ds);
        StateHasChanged();
    }
}
