using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.PropertyEditing;

public partial class PropertyCategory
{
    [CascadingParameter] private PropertyViewOptions? View { get; set; }
    [CascadingParameter(Name = "ActiveExpressionFilter")] private Func<ValueTask>? ActiveExpressionFilter { get; set; }
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public bool Accent { get; set; }
}
