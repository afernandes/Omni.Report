using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Metadata;

namespace Reporting.Designer.Blazor.Features.Formatting;

internal static class SelectionEdit
{
    public static bool IsBound(ElementViewModel item, string path) =>
        item.GetPropertyExpression(path) is not null ||
        PropertyBindingPaths.FindConflict(item.PropertyExpressions.Keys, path) is not null;

    public static bool Apply(IReadOnlyList<ElementViewModel> items, CommandHistory? history,
        string description, Action<ElementViewModel> update, params string[] paths)
    {
        if (items.Any(item => SelectionCommands.IsProtected(item) || paths.Any(path => IsBound(item, path))))
            return false;

        var commands = new List<IDesignerCommand>();
        foreach (var item in items)
        {
            var before = item.ToElement();
            var draft = ElementViewModel.FromElement(before);
            draft.IsLocked = item.IsLocked;
            update(draft);
            var after = draft.ToElement();
            if (!Equals(before, after) || item.IsLocked != draft.IsLocked)
            {
                commands.Add(new ElementSnapshotCommand(item, before, after, item.IsLocked, draft.IsLocked));
            }
        }
        if (commands.Count == 0) return true;
        var command = new CompositeCommand(description, commands);
        if (history is null) command.Execute();
        else history.Push(command);
        return true;
    }
}
