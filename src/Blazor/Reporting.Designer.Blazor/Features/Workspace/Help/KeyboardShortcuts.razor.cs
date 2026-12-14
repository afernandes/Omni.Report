using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Services;

namespace Reporting.Designer.Blazor.Components;

public partial class KeyboardShortcuts
{
    [Parameter, EditorRequired]
    public IReadOnlyList<DesignerCommand> Commands { get; set; } = [];
}
