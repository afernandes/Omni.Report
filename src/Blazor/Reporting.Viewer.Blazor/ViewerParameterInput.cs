using System.Collections;
using System.ComponentModel;
using System.Globalization;
using Reporting.Parameters;

namespace Reporting.Viewer.Blazor;

internal static class ViewerParameterInput
{
    public static string[] Format(object? value) => value switch
    {
        null => [],
        string text => [text],
        IEnumerable items => items.Cast<object?>().Select(FormatScalar).ToArray(),
        _ => [FormatScalar(value)]
    };

    private static string FormatScalar(object? value) => value switch
    {
        DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };

    public static bool TryRead(ReportParameter parameter, string[] raw, out object? value)
    {
        value = null;
        var type = Nullable.GetUnderlyingType(parameter.ValueType) ?? parameter.ValueType;
        if (raw.Length == 0 || raw.All(string.IsNullOrWhiteSpace) && !(type == typeof(string) && parameter.AllowBlank))
        {
            return !parameter.Required || parameter.Nullable || parameter.DefaultValueExpression is not null;
        }
        try
        {
            object? ConvertOne(string input) => type == typeof(string) ? input
                : TypeDescriptor.GetConverter(type).ConvertFromInvariantString(input);
            value = parameter.AllowMultiple ? raw.Select(ConvertOne).ToArray() : ConvertOne(raw[0]);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException or NotSupportedException)
        {
            return false;
        }
    }
}
