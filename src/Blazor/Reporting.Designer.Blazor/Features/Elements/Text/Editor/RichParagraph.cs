namespace Reporting.Designer.Blazor.Components;

internal sealed record RichParagraph(RichRun[] Runs, string? Align = null, double Indent = 0,
     double Before = 0, double After = 0, double Spacing = 0, string? Marker = null);
