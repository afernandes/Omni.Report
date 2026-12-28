using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.PropertyEditing.Sections;

public partial class AutomaticNumberSelect
{
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter, EditorRequired] public string AutomaticLabel { get; set; } = "";
    [Parameter] public int Automatic { get; set; }
    [Parameter] public int Minimum { get; set; }
    [Parameter] public int Maximum { get; set; }
    [Parameter] public int Value { get; set; }
    [Parameter] public EventCallback<int> ValueChanged { get; set; }

    private Task NotifyChange(int value) => ValueChanged.InvokeAsync(value);
}
