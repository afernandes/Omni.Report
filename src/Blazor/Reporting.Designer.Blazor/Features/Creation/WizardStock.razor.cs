using Microsoft.AspNetCore.Components;
using Reporting.Authoring;
using Reporting.Paper;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class WizardStock
{
    [Parameter, EditorRequired] public WizardBusinessOptions Options { get; set; } = default!;
    [Parameter, EditorRequired] public PageSetup Paper { get; set; } = default!;
    [Parameter] public EventCallback Changed { get; set; }

    private async Task UseAsync(LabelStock stock)
    {
        Options.Select(stock);
        await Changed.InvokeAsync();
    }
}
