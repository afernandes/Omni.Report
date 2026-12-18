using Microsoft.AspNetCore.Components;
using Reporting.Authoring;
using Reporting.Styling;
using System.Globalization;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class WizardColumns
{
    [Parameter, EditorRequired] public IReadOnlyList<BlueprintField> Fields { get; set; } = [];
    [Parameter, EditorRequired] public Dictionary<string, BlueprintColumn> Columns { get; set; } = [];
    [Parameter] public List<BlueprintField>? Movable { get; set; }

    private BlueprintColumn Current(string key) => Columns.GetValueOrDefault(key) ?? new BlueprintColumn(key);

    private void Toggle(string name, bool enabled)
    {
        if (enabled) Columns[name] = new(name);
        else Columns.Remove(name);
    }

    private void Move(BlueprintField field, int offset)
    {
        if (Movable is null) return;
        var index = Movable.IndexOf(field);
        var other = index + offset;
        if (index < 0 || other < 0 || other >= Movable.Count) return;
        (Movable[index], Movable[other]) = (Movable[other], Movable[index]);
    }

    private static double? Width(string? value) => double.TryParse(value, CultureInfo.InvariantCulture, out var mm) ? mm : null;
}
