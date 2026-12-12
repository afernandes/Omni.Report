using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Formatting;

/// <summary>Returns the IDs of registered commands applicable to the current selection.</summary>
public interface IDesignerToolbarProvider
{
    IEnumerable<string> GetCommands(DesignerState state);
}
