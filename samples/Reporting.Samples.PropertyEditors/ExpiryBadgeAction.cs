using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Samples.ExpiryBadge;

namespace Reporting.Samples.PropertyEditors;

public sealed class ExpiryBadgeAction : IDesignerAction, IDesignerToolbarProvider
{
    public DesignerCommand Command { get; } = new("badge.caption", "Toggle caption", "Edit", "type");

    public string? UnavailableReason(DesignerState state)
    {
        if (state.SelectedElements.Count != 1 || state.SelectedElement?.ExternalComponentType != typeof(ExpiryBadgeElement))
            return "Select an expiry badge.";
        return state.SelectedElement.GetPropertyExpression(nameof(ExpiryBadgeElement.ShowCaption)) is not null
            ? "Edit the expression first" : null;
    }

    public IEnumerable<string> GetCommands(DesignerState state)
    {
        if (state.SelectedElement?.ExternalComponentType == typeof(ExpiryBadgeElement)) yield return Command.Id;
    }

    public IDesignerCommand? CreateCommand(DesignerState state)
    {
        if (UnavailableReason(state) is not null || state.SelectedElement is not { } item) return null;
        var path = PropertyGridDescriptors.ForPath(typeof(ExpiryBadgeElement), nameof(ExpiryBadgeElement.ShowCaption));
        bool Read() => ((ExpiryBadgeElement)item.ToElement()).ShowCaption;
        return new ChangePropertyCommand<bool>(Command.Title, Read, value => item.ApplyMetaSet(path, value), !Read());
    }
}
