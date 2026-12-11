using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class NumberPropertyEditor
{
    private Task ChangeValue(ChangeEventArgs args)
    {
        var text = args.Value?.ToString();
        if (string.IsNullOrEmpty(text))
            return Context.Property.IsNullable ? Context.SetValueAsync(null) : Task.CompletedTask;

        var type = Nullable.GetUnderlyingType(Context.Property.Type) ?? Context.Property.Type;
        try
        {
            return Context.SetValueAsync(Convert.ChangeType(text, type, CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is OverflowException or FormatException)
        {
            return Task.CompletedTask;
        }
    }
}
