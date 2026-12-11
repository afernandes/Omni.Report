namespace Reporting.Designer.Blazor.PropertyEditing;

/// <summary>A stored literal and its independent display label.</summary>
public sealed record PropertyOption<T>(T Value, string Label);
