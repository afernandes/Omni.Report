using Microsoft.AspNetCore.Components;
using Reporting.Authoring;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class WizardKeys
{
    [Parameter, EditorRequired] public IReadOnlyList<BlueprintField> Fields { get; set; } = [];
    [Parameter, EditorRequired] public List<BlueprintKey> Keys { get; set; } = [];
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter] public EventCallback Changed { get; set; }

    [Parameter] public IReadOnlyList<BlueprintKey> Excluded { get; set; } = [];

    private bool Unavailable(string name) => Excluded.Any(key => key.Field == name) || Keys.Any(key => key.Field == name);

    private async Task AddAsync()
    {
        var next = Fields.FirstOrDefault(field => !Unavailable(field.Name));
        if (next is null) return;
        Keys.Add(new(next.Name));
        await Changed.InvokeAsync();
    }

    private async Task RemoveAsync(int index)
    {
        Keys.RemoveAt(index);
        await Changed.InvokeAsync();
    }
}
