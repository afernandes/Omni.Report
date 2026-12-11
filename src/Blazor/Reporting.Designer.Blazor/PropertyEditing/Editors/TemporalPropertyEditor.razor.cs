using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class TemporalPropertyEditor
{
    private static readonly CultureInfo HtmlCulture = CultureInfo.InvariantCulture;
    private Type ValueType => Nullable.GetUnderlyingType(Context.Property.Type) ?? Context.Property.Type;
    private string InputType => ValueType == typeof(DateOnly) ? "date" : ValueType == typeof(TimeOnly) ? "time" : "datetime-local";

    private string? FormattedValue => Context.Value switch
    {
        DateOnly date => date.ToString("yyyy-MM-dd", HtmlCulture),
        TimeOnly time => time.ToString("HH:mm:ss.fff", HtmlCulture),
        DateTime dateTime => dateTime.ToString("yyyy-MM-ddTHH:mm:ss.fff", HtmlCulture),
        DateTimeOffset timestamp => timestamp.ToString("yyyy-MM-ddTHH:mm:ss.fff", HtmlCulture),
        _ => null,
    };

    private Task ChangeValue(ChangeEventArgs args)
    {
        var input = args.Value?.ToString();
        if (string.IsNullOrEmpty(input))
            return Context.Property.IsNullable ? Context.SetValueAsync(null) : Task.CompletedTask;
        if (ValueType == typeof(DateOnly) && DateOnly.TryParseExact(input, "yyyy-MM-dd", HtmlCulture, DateTimeStyles.None, out var date))
            return Context.SetValueAsync(date);
        if (ValueType == typeof(TimeOnly) && TimeOnly.TryParse(input, HtmlCulture, out var time))
            return Context.SetValueAsync(time);
        if (DateTime.TryParse(input, HtmlCulture, DateTimeStyles.None, out var dateTime))
        {
            if (ValueType == typeof(DateTimeOffset))
            {
                var offset = Context.Value is DateTimeOffset previous ? previous.Offset : TimeSpan.Zero;
                return Context.SetValueAsync(new DateTimeOffset(dateTime, offset));
            }
            if (ValueType == typeof(DateTime))
                return Context.SetValueAsync(DateTime.SpecifyKind(dateTime, Context.Value is DateTime previous ? previous.Kind : DateTimeKind.Unspecified));
        }
        return Task.CompletedTask;
    }
}
