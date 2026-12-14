namespace Reporting.Designer.Blazor.PropertyEditing;

/// <summary>A closed set of typed literals, or suggestions for a free-text property.</summary>
public sealed record PropertyOptions(IReadOnlyList<PropertyOption<object?>> Items, bool AllowCustomText);
