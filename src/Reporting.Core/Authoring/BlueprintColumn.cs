using Reporting.Styling;

namespace Reporting.Authoring;

/// <summary>A printed field. A null width shares the remaining space with other automatic columns.</summary>
public sealed record BlueprintColumn(string Field, string? Title = null, string? Format = null,
    double? WidthMm = null, HorizontalAlignment Alignment = HorizontalAlignment.Left);
