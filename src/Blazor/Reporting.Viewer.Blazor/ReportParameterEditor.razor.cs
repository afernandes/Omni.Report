using Microsoft.AspNetCore.Components;

namespace Reporting.Viewer.Blazor;

/// <summary>Scalar input used by both the viewer and the designer's runtime parameter dialog.</summary>
public partial class ReportParameterEditor
{
    [Parameter, EditorRequired] public string Id { get; set; } = string.Empty;
    [Parameter] public string InputType { get; set; } = "text";
    [Parameter] public string? InputMode { get; set; }
    [Parameter] public string? Step { get; set; }
    [Parameter] public string? Value { get; set; }
    [Parameter] public string? Placeholder { get; set; }
    [Parameter] public string? DescribedBy { get; set; }
    [Parameter] public bool Invalid { get; set; }
    [Parameter] public EventCallback<string> ValueChanged { get; set; }
    [Parameter] public EventCallback<string> OnCommit { get; set; }

    private Task InputAsync(ChangeEventArgs args) => ValueChanged.InvokeAsync(args.Value?.ToString() ?? string.Empty);

    private Task CommitAsync(ChangeEventArgs args) => OnCommit.HasDelegate
        ? OnCommit.InvokeAsync(args.Value?.ToString() ?? string.Empty)
        : InputAsync(args);
}
