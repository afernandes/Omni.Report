using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Components;

public partial class ParametersList
{
    [Parameter, EditorRequired] public IReadOnlyList<DesignerParameter> Parameters { get; set; } = [];
    [Parameter] public EventCallback<DesignerParameter> OnEdit { get; set; }
    [Parameter] public EventCallback<DesignerParameter> OnRemove { get; set; }
}
