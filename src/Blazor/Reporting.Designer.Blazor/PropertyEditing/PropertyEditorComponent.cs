using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Components;

namespace Reporting.Designer.Blazor.PropertyEditing;

/// <summary>Base component for literal editors provided by the Designer or by a host Razor library.</summary>
public abstract class PropertyEditorComponent : LocalizedDesignerComponent
{
    protected static double ParseNumber(object? value) =>
        double.TryParse(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : 0;

    [Parameter, EditorRequired] public PropertyEditorContext Context { get; set; } = default!;
}
