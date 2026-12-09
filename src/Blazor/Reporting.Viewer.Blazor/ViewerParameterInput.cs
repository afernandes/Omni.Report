using System.Collections;
using System.ComponentModel;
using System.Globalization;
using Reporting.Parameters;

namespace Reporting.Viewer.Blazor;

internal static class ViewerParameterInput
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy"];
    private static readonly string[] DateTimeFormats =
        ["yyyy-MM-dd", "dd/MM/yyyy", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", "O"];
    private static readonly string[] OffsetFormats =
        ["yyyy-MM-dd'T'HH:mmzzz", "yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"];

    internal static string InputType(Type valueType)
    {
        var type = Nullable.GetUnderlyingType(valueType) ?? valueType;
        if (type == typeof(DateOnly)) return "date";
        if (type == typeof(DateTime)) return "datetime-local";
        if (type == typeof(TimeOnly)) return "time";
        if (type.IsEnum) return "text";
        return Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.UInt64 ? "number" : "text";
    }

    internal static bool IsFractional(Type valueType) =>
        Type.GetTypeCode(Nullable.GetUnderlyingType(valueType) ?? valueType) is TypeCode.Decimal or TypeCode.Double or TypeCode.Single;

    internal static string[] Format(ReportParameter parameter, object? value)
    {
        string Scalar(object? item)
        {
            if (parameter.AvailableValues is not null) return Convert.ToString(item, Invariant) ?? string.Empty;
            if (item is string text && InputType(parameter.ValueType) is "date" or "datetime-local" or "time" &&
                TryRead(parameter with { AllowMultiple = false }, [text], out var parsed))
            {
                item = parsed;
            }
            return item switch
            {
                DateTime date => date.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", Invariant),
                DateOnly date => date.ToString("yyyy-MM-dd", Invariant),
                TimeOnly time => time.ToString("HH:mm:ss.FFFFFFF", Invariant),
                DateTimeOffset date => date.ToString("O", Invariant),
                _ => Convert.ToString(item, CultureInfo.CurrentCulture) ?? string.Empty
            };
        }
        return value switch
        {
            null => [],
            string text => [Scalar(text)],
            IEnumerable items => items.Cast<object?>().Select(Scalar).ToArray(),
            _ => [Scalar(value)]
        };
    }

    public static bool TryRead(ReportParameter parameter, string[] raw, out object? value)
    {
        value = null;
        var type = Nullable.GetUnderlyingType(parameter.ValueType) ?? parameter.ValueType;
        if (parameter.AllowMultiple && parameter.AvailableValues is null)
        {
            raw = raw.Where(input => input.Length > 0).ToArray();
        }
        if (raw.Length == 0 || raw.All(string.IsNullOrWhiteSpace) && !(type == typeof(string) && parameter.AllowBlank))
        {
            return !parameter.Required || parameter.Nullable || parameter.DefaultValueExpression is not null;
        }

        object? ConvertOne(string input)
        {
            if (type == typeof(string)) return input;
            if (parameter.AvailableValues is null)
            {
                if (type == typeof(DateOnly)) return DateOnly.ParseExact(input, DateFormats, Invariant, DateTimeStyles.None);
                if (type == typeof(DateTime)) return DateTime.ParseExact(input, DateTimeFormats, Invariant, DateTimeStyles.RoundtripKind);
                if (type == typeof(DateTimeOffset))
                {
                    var timestamp = input.EndsWith('Z') ? input[..^1] + "+00:00" : input;
                    return DateTimeOffset.ParseExact(timestamp, OffsetFormats, Invariant, DateTimeStyles.None);
                }
                if (IsFractional(type))
                {
                    // A comma or a point is a decimal separator. Grouped amounts are deliberately rejected.
                    var number = input.Replace(',', '.');
                    if (type == typeof(decimal)) return decimal.Parse(number, NumberStyles.Float, Invariant);
                    if (type == typeof(float)) return float.Parse(number, NumberStyles.Float, Invariant);
                    return double.Parse(number, NumberStyles.Float, Invariant);
                }
            }
            return TypeDescriptor.GetConverter(type).ConvertFromInvariantString(input);
        }
        try
        {
            value = parameter.AllowMultiple ? raw.Select(ConvertOne).ToArray() : ConvertOne(raw[0]);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException or NotSupportedException)
        {
            return false;
        }
    }
}
