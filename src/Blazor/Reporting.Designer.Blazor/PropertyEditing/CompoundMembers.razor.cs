using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Services;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.PropertyEditing;

public partial class CompoundMembers
{
    [Parameter, EditorRequired] public ReportElement Model { get; set; } = default!;
    [Parameter, EditorRequired] public PropertyGridDescriptor Descriptor { get; set; } = default!;
    [Parameter, EditorRequired] public EventCallback<(PropertyGridDescriptor Property, object? Value)> ValueChanged { get; set; }
    [Parameter] public EventCallback<string> OnEditExpression { get; set; }
    [Parameter] public EventCallback<string> OnRemoveExpression { get; set; }
    private bool _expanded;
    private void Toggle() => _expanded = !_expanded;
}
