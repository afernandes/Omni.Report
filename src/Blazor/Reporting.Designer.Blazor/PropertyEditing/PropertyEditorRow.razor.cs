using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Reporting.Designer.Blazor.Services;

namespace Reporting.Designer.Blazor.PropertyEditing;

public partial class PropertyEditorRow
{
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Parameter, EditorRequired] public Type OwnerType { get; set; } = default!;
    [Parameter, EditorRequired] public PropertyGridDescriptor Descriptor { get; set; } = default!;
    [Parameter] public object? Value { get; set; }
    [Parameter] public string? ExpressionButtonTitle { get; set; }
    [Parameter] public string? Expression { get; set; }
    [Parameter, EditorRequired] public EventCallback<object?> ValueChanged { get; set; }
    [Parameter, EditorRequired] public EventCallback<string> OnEditExpression { get; set; }
    [Parameter, EditorRequired] public EventCallback<string> OnRemoveExpression { get; set; }
    [Parameter] public bool Expanded { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private readonly Dictionary<string, object> _parameters = new();
    private string _id = string.Empty;
    private Type? _component;
    private bool _override;

    protected override void OnParametersSet()
    {
        var registry = Services.GetService<IOptions<PropertyEditorRegistry>>()?.Value ?? PropertyEditorRegistry.Default;
        (_id, _component, _override) = registry.Resolve(OwnerType, Descriptor);
        _parameters[nameof(PropertyEditorComponent.Context)] = new PropertyEditorContext(Descriptor, Value, T(Descriptor.Label), ValueChanged);
    }

    private Task EditExpression() => OnEditExpression.InvokeAsync(Descriptor.Path);
    private Task RemoveExpression() => OnRemoveExpression.InvokeAsync(Descriptor.Path);
}
