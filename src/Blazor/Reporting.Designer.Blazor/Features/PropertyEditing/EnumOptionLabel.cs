using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace Reporting.Designer.Blazor.PropertyEditing;

internal static class EnumOptionLabel
{
    internal static string For(object value)
    {
        var name = value.ToString()!;
        var field = value.GetType().GetField(name);
        return field?.GetCustomAttribute<DisplayAttribute>()?.GetName()
            ?? field?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? name;
    }
}
