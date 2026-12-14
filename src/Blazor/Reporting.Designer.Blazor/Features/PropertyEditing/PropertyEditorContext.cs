using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Services;

namespace Reporting.Designer.Blazor.PropertyEditing;

/// <summary>The typed literal, its metadata and a callback into the owner's editing transaction.</summary>
public sealed record PropertyEditorContext(
    PropertyGridDescriptor Property,
    object? Value,
    string Label,
    EventCallback<object?> ValueChanged)
{
    /// <summary>Commits a literal of the property's CLR type. Null clears a nullable property.</summary>
    public Task SetValueAsync(object? value)
    {
        var expected = Nullable.GetUnderlyingType(Property.Type) ?? Property.Type;
        if (value is null ? !Property.IsNullable : !expected.IsInstanceOfType(value))
            throw new ArgumentException($"The value for {Property.Path} must be assignable to {Property.Type}.", nameof(value));
        return ValueChanged.InvokeAsync(value);
    }
}
