using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.PropertyEditing;

public partial class PropertyChoiceInput
{
    [Parameter, EditorRequired] public PropertyOptions Options { get; set; } = default!;
    [Parameter] public string Label { get; set; } = string.Empty;
    [Parameter] public object? Value { get; set; }
    [CascadingParameter(Name = "ImmediateChoiceInput")] public bool Immediate { get; set; }
    [Parameter] public bool Nullable { get; set; }
    [Parameter] public EventCallback<object?> ValueChanged { get; set; }
    private readonly string _listId = $"property-options-{Guid.NewGuid():N}";

    private Task ChangeText(ChangeEventArgs args)
    {
        var text = args.Value?.ToString() ?? string.Empty;
        return ValueChanged.InvokeAsync(Nullable && text.Length == 0 ? null : text);
    }

    private Task SelectOption(ChangeEventArgs args)
    {
        var key = args.Value?.ToString();
        if (key == string.Empty && Nullable) return ValueChanged.InvokeAsync(null);
        return int.TryParse(key, out var index) && index >= 0 && index < Options.Items.Count
            ? ValueChanged.InvokeAsync(Options.Items[index].Value) : Task.CompletedTask;
    }
}
