using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Diagnostics;

/// <summary>A trusted host panel, scoped to the active Designer.</summary>
public interface IDesignerPanel
{
    string Id { get; }
    string Title { get; }
    RenderFragment Render(DesignerState state);
}
