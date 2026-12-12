using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.Services;
using Microsoft.AspNetCore.Components;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class ColorPropertyEditor
{
    [CascadingParameter] private DesignerResources? Resources { get; set; }
    private readonly string _palette = $"palette-{Guid.NewGuid():N}";

    private async Task ChooseAsync(Color current, ChangeEventArgs args)
    {
        var value = ColorHexUtil.WithRgb(current, args.Value?.ToString());
        await Context.SetValueAsync(value);
        if (Resources is not null) await Resources.RememberAsync(value);
    }

    private Task SetAlpha(Color color, ChangeEventArgs args) =>
        byte.TryParse(args.Value?.ToString(), out var alpha)
            ? Context.SetValueAsync(color with { A = alpha })
            : Task.CompletedTask;
}
