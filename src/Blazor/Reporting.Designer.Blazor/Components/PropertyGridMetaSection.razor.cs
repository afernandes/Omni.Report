using Microsoft.AspNetCore.Components;
using Reporting.Elements;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Components;

public partial class PropertyGridMetaSection
{
    protected override ElementViewModel? EditedElement => Element;
    /// <summary>Restricts a component dialog to its own property group.</summary>
    [Parameter] public string? Category { get; set; }
    [Parameter] public ElementViewModel? Element { get; set; }

    /// <summary>Immutable owner for hosts that embed the grid independently of the design canvas.</summary>
    [Parameter] public ReportElement? Model { get; set; }
    [Parameter] public EventCallback<ReportElement> ModelChanged { get; set; }
    [Parameter] public EventCallback<string> OnEditExpression { get; set; }

    [Parameter] public ReportDefinitionViewModel? Report { get; set; }
    [CascadingParameter] private PropertyEditing.PropertyViewOptions? View { get; set; }

    private void Reset(PropertyGridDescriptor[] fields)
    {
        if (Report is null || Element is null) return;
        var selection = new Features.Formatting.PropertySelection([Element], Report, EditHistory);
        selection.Reset(fields.Where(p => !selection.IsBound(p)));
        _model = Element.ToElement();
    }

    private ReportElement _model = default!;
    private Type _ownerType = default!;
    private IReadOnlyList<PropertyGridDescriptor> _descriptors = [];

    protected override void OnParametersSet()
    {
        _model = Element?.ToElement() ?? Model ?? throw new InvalidOperationException("A report element is required.");
        _ownerType = _model.GetType();
        var descriptors = PropertyGridDescriptors.For(_ownerType);
        _descriptors = Category is null ? descriptors : descriptors.Where(d => d.Category == Category).ToArray();
    }

    private async Task SetLiteral(PropertyGridDescriptor descriptor, object? value)
    {
        if (Element is not null)
        {
            Element.ApplyMetaSet(descriptor, value);
            _model = Element.ToElement();
        }
        else
        {
            await ModelChanged.InvokeAsync((ReportElement)descriptor.Set(_model, value));
        }
    }

    private async Task RemoveExpression(string path)
    {
        if (Element is not null)
        {
            Element.SetPropertyExpression(path, null);
            _model = Element.ToElement();
        }
        else
        {
            var remaining = _model.PropertyExpressions.Where(pair => pair.Key != path);
            await ModelChanged.InvokeAsync(_model with { PropertyExpressions = new(remaining) });
        }
    }
}
