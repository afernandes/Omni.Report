using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Services;
using Reporting.Elements;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.PropertyEditing;

public partial class ElementPropertyRow
{
    [Parameter, EditorRequired] public ElementViewModel Element { get; set; } = default!;
    [Parameter, EditorRequired] public ReportElement Model { get; set; } = default!;
    [Parameter, EditorRequired] public string Path { get; set; } = default!;
    [Parameter, EditorRequired] public string Label { get; set; } = default!;
    [Parameter, EditorRequired] public EventCallback<string> OnEditExpression { get; set; }
    [Parameter] public object? DefaultOverride { get; set; }
    [Parameter] public string? InputLabel { get; set; }
    [Parameter] public string? ExpressionButtonTitle { get; set; }
    [Parameter] public bool HasContentExpression { get; set; }
    [Parameter] public bool Expanded { get; set; }
    [Parameter] public bool PreferChildContent { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override ElementViewModel EditedElement => Element;
    private Type _ownerType = default!;
    private PropertyGridDescriptor _descriptor = default!;

    protected override void OnParametersSet()
    {
        _ownerType = Model.GetType();
        var descriptor = PropertyGridDescriptors.ForPath(_ownerType, Path);
        _descriptor = descriptor with
        {
            Label = Label,
            DefaultValue = DefaultOverride ?? descriptor.DefaultValue,
            ExplicitEditor = descriptor.ExplicitEditor && !(PreferChildContent && ChildContent is not null)
        };
    }
}
