using Microsoft.AspNetCore.Components;
using Reporting.Authoring;
using Reporting.Designer.Blazor.Features.Tablix.Data;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class WizardMatrix
{
    [Parameter, EditorRequired] public WizardMatrixOptions Options { get; set; } = default!;
    [Parameter] public IReadOnlyList<BlueprintIssue> Issues { get; set; } = [];
    [Parameter] public EventCallback Changed { get; set; }

    private async Task AddAsync()
    {
        var field = Options.Fields.FirstOrDefault(f => f.IsNumeric && Options.Measures.All(m => m.Field != f.Name));
        Options.Measures.Add(field is null ? new(null, T("Records"), TablixAggregation.Count) : new(field.Name, field.Caption));
        await Changed.InvokeAsync();
    }

    private async Task MoveAsync(int index, int offset)
    {
        if (offset == 0) Options.Measures.RemoveAt(index);
        else MatrixDraft.Move(Options.Measures, index, offset);
        await Changed.InvokeAsync();
    }

    private void SelectField(int index, string? name)
    {
        var value = Options.Measures[index];
        var field = Options.Fields.FirstOrDefault(f => f.Name == name);
        var previous = Options.Fields.FirstOrDefault(f => f.Name == value.Field)?.Caption ?? T("Records");
        Options.Measures[index] = value with
        {
            Field = field?.Name,
            ConfirmNumeric = false,
            Title = value.Title == previous ? field?.Caption ?? T("Records") : value.Title,
            Aggregation = field is null ? TablixAggregation.Count : value.Aggregation
        };
    }
}
