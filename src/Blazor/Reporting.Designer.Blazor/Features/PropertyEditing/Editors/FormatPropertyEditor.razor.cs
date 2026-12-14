namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class FormatPropertyEditor
{
    private static readonly HashSet<string> KnownFormats = new(StringComparer.Ordinal)
    {
        "C", "N0", "N2", "P", "dd/MM/yyyy", "HH:mm", "dd/MM/yyyy HH:mm",
    };
    private bool _custom;

    private Task OnFormatPreset(string? value)
    {
        _custom = value == "__custom__";
        return _custom ? Task.CompletedTask : Context.SetValueAsync(string.IsNullOrEmpty(value) ? null : value);
    }

    private Task OnCustomFormatTyped(string? value)
    {
        _custom = !KnownFormats.Contains(value ?? string.Empty);
        return Context.SetValueAsync(string.IsNullOrEmpty(value) ? null : value);
    }
}
