using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.Features.Workspace;

public partial class WorkspaceDialog
{
    [Parameter, EditorRequired] public WorkspacePreferences Value { get; set; } = new();
    [Parameter] public EventCallback<WorkspacePreferences> Apply { get; set; }
    [Parameter] public EventCallback Close { get; set; }
    [Parameter] public EventCallback Reset { get; set; }

    private int _precision;
    private string _propertyUnit = "mm";
    private string _unit = "cm";
    private double _grid;
    private int _tolerance;
    private bool _margins, _boundaries, _guides, _hidden;

    protected override void OnInitialized()
    {
        _unit = Value.Unit;
        _precision = Value.Precision;
        _propertyUnit = Value.PropertyUnit;
        _grid = Value.GridMillimeters;
        _tolerance = Value.GuideTolerance;
        _margins = Value.ShowMargins;
        _boundaries = Value.ShowBoundaries;
        _guides = Value.ShowGuides;
        _hidden = Value.ShowHidden;
    }

    private Task ApplyAsync() => Apply.InvokeAsync(Value with
    {
        PropertyUnit = _propertyUnit,
        Precision = _precision,
        Unit = _unit,
        GridMillimeters = _grid,
        GuideTolerance = _tolerance,
        ShowMargins = _margins,
        ShowBoundaries = _boundaries,
        ShowGuides = _guides,
        ShowHidden = _hidden
    });
}
