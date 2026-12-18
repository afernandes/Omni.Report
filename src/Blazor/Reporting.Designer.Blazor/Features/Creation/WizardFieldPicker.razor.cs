using Microsoft.AspNetCore.Components;
using Reporting.Authoring;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class WizardFieldPicker
{
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter, EditorRequired] public IReadOnlyList<BlueprintField> Fields { get; set; } = [];
    [Parameter] public BlueprintIssue? Issue { get; set; }
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
}
