using Microsoft.AspNetCore.Components;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class ColorPropertyEditor
{
    private Task SetAlpha(Color color, ChangeEventArgs args) =>
        byte.TryParse(args.Value?.ToString(), out var alpha)
            ? Context.SetValueAsync(color with { A = alpha })
            : Task.CompletedTask;
}
