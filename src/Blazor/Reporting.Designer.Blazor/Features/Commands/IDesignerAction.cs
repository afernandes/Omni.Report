using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Commands;

/// <summary>Register through DI. Return an undoable edit, or null for a read-only action.</summary>
public interface IDesignerAction
{
    DesignerCommand Command { get; }
    string? UnavailableReason(DesignerState state);
    IDesignerCommand? CreateCommand(DesignerState state);
}
