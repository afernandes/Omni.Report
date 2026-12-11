using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Reporting.Designer.Blazor.Services;

namespace Reporting.Designer.Blazor.PropertyEditing;

public partial class PropertyEditorRow
{
    [CascadingParameter] private PropertyOptionContext? OptionsContext { get; set; }
    [Parameter] public Reporting.Elements.ReportElement? Owner { get; set; }
    [Parameter] public string? InputLabel { get; set; }
    private PropertyOptions? _choices;
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Parameter, EditorRequired] public Type OwnerType { get; set; } = default!;
    [Parameter, EditorRequired] public PropertyGridDescriptor Descriptor { get; set; } = default!;
    [Parameter] public object? Value { get; set; }
    [Parameter] public string? ExpressionButtonTitle { get; set; }
    [Parameter] public string? Expression { get; set; }
    [Parameter, EditorRequired] public EventCallback<object?> ValueChanged { get; set; }
    [Parameter] public EventCallback<(PropertyGridDescriptor Property, object? Value)> MemberValueChanged { get; set; }
    [Parameter, EditorRequired] public EventCallback<string> OnEditExpression { get; set; }
    [Parameter, EditorRequired] public EventCallback<string> OnRemoveExpression { get; set; }
    [Parameter] public bool Expanded { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private readonly Dictionary<string, object> _parameters = new();
    private string _id = string.Empty;
    private Type? _component;
    private bool _override;
    private bool _membersOpen;
    private bool HasMembers => MemberValueChanged.HasDelegate && Owner is not null &&
        Reporting.Metadata.ReportCompoundAttribute.For(Descriptor.Type) is not null;

    protected override void OnParametersSet()
    {
        var registry = Services.GetService<IOptions<PropertyEditorRegistry>>()?.Value ?? PropertyEditorRegistry.Default;
        (_id, _component, _override) = registry.Resolve(OwnerType, Descriptor);
        var context = Owner is null ? OptionsContext : new PropertyOptionContext(Owner, OptionsContext?.DataSources ?? [], OptionsContext?.DataSetName);
        _choices = context is null ? null : registry.OptionsFor(context, Descriptor.Path, _override);
        _parameters[nameof(PropertyEditorComponent.Context)] = new PropertyEditorContext(Descriptor, Value, T(Descriptor.Label), ValueChanged);
    }

    private bool _showConflict;
    private string? ConflictingPath => Owner is null ? null :
        Reporting.Metadata.PropertyBindingPaths.FindConflict(Owner.PropertyExpressions.Keys, Descriptor.Path);

    private Task EditExpression()
    {
        _showConflict = ConflictingPath is not null;
        return _showConflict ? Task.CompletedTask : OnEditExpression.InvokeAsync(Descriptor.Path);
    }
    private Task RemoveExpression() => OnRemoveExpression.InvokeAsync(Descriptor.Path);
}
