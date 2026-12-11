namespace Reporting.Samples.PropertyEditors;

public partial class BusinessCalendarEditor
{
    private readonly string _inputId = $"expiry-{Guid.NewGuid():N}";

    private Task SelectDate(DateOnly? value) => Context.SetValueAsync(value);
}
