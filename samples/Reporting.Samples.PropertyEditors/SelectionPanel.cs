using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Diagnostics;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Samples.PropertyEditors;

public sealed class SelectionPanel : IDesignerPanel
{
    public string Id => "component-id";
    public string Title => "Selected component";
    public RenderFragment Render(DesignerState state) => builder =>
        builder.AddContent(0, state.SelectedElement?.Id ?? "—");
}
