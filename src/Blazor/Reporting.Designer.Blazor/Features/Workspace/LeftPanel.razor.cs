using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Printing;
namespace Reporting.Designer.Blazor.Components;

public partial class LeftPanel
{
    [Parameter] public Reporting.Components.ReportComponentCatalog Components { get; set; } = Reporting.Components.ReportComponentCatalog.Empty;
    [Parameter] public EventCallback<Reporting.Components.ReportComponentRegistration> OnAddComponent { get; set; }
    [Parameter, EditorRequired] public IReadOnlyList<DesignerDataSource> DataSources { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyList<DesignerParameter> Parameters { get; set; } = default!;
    [Parameter] public System.Collections.ObjectModel.ObservableCollection<DesignerRelation>? Relations { get; set; }
    [Parameter] public EventCallback<DesignerElementKind> OnAdd { get; set; }
    [Parameter] public EventCallback<ElementToolbox.SystemFieldDescriptor> OnAddSystemField { get; set; }
    [Parameter] public EventCallback OnAddParameter { get; set; }
    [Parameter] public EventCallback<DesignerParameter> OnRemoveParameter { get; set; }
    [Parameter] public IReadOnlyList<DesignerVariable>? Variables { get; set; }
    [Parameter] public EventCallback OnAnalysis { get; set; }
    [Parameter] public EventCallback OnAddVariable { get; set; }
    [Parameter] public EventCallback<DesignerVariable> OnRemoveVariable { get; set; }
    [Parameter] public EventCallback OnAddDataSource { get; set; }
    [Parameter] public EventCallback<DesignerDataSource> OnEditDataSource { get; set; }

    [Parameter] public EventCallback<DesignerParameter> OnEditParameter { get; set; }

    private int _tab;
    private bool _sourcesOpen = true;
    private bool _parametersOpen = true;
    private bool _variablesOpen;
    private bool _focusParameters;
    private string _search = "";
    private DataGroup? _parameterGroup;

    internal void ShowToolbox()
    {
        _tab = 0;
        StateHasChanged();
    }

    public void ShowDataSources()
    {
        _tab = 1;
        _search = "";
        _sourcesOpen = true;
        StateHasChanged();
    }

    public void ShowParameters()
    {
        _tab = 1;
        _search = "";
        _parametersOpen = true;
        _focusParameters = true;
        StateHasChanged();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusParameters && _parameterGroup is not null)
        {
            _focusParameters = false;
            await _parameterGroup.FocusAsync();
        }
    }

    private bool Matches(string? text) =>
        string.IsNullOrEmpty(_search) || text?.Contains(_search, StringComparison.OrdinalIgnoreCase) == true;

    private void Search(ChangeEventArgs args)
    {
        _search = args.Value?.ToString() ?? "";
        if (_search.Length > 0)
            _sourcesOpen = _parametersOpen = _variablesOpen = true;
    }

    private Task AddSource()
    {
        _sourcesOpen = true;
        _search = "";
        return OnAddDataSource.InvokeAsync();
    }

    private Task AddParameter()
    {
        _parametersOpen = true;
        _search = "";
        return OnAddParameter.InvokeAsync();
    }

    private Task AddVariable()
    {
        _variablesOpen = true;
        _search = "";
        return OnAddVariable.InvokeAsync();
    }
}
