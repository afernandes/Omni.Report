using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.Features.Formatting;

public partial class ColorChoices
{
    [CascadingParameter] private DesignerResources? Resources { get; set; }
    [Parameter, EditorRequired] public string Id { get; set; } = "";
}
