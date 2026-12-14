using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.PropertyEditing.Sections;

/// <summary>A specialized property section registered for a report element type.</summary>
public abstract class PropertySectionComponent : DesignerEditComponent
{
    [Parameter, EditorRequired] public PropertySectionContext Context { get; set; } = default!;
    protected override ElementViewModel EditedElement => Context.Element;
}
