using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Formatting;

internal static class SelectionEdit
{
    public static bool IsBound(ElementViewModel item, string path) =>
        item.Bindings.IsBound(path);

    public static bool Apply(IReadOnlyList<ElementViewModel> items, CommandHistory? history,
        string description, Action<ElementViewModel> update, params string[] paths)
    {
        if (items.Any(item => SelectionCommands.IsProtected(item) || paths.Any(path => IsBound(item, path))))
            return false;

        if (items.FirstOrDefault()?.CellOwner is { } table)
        {
            if (items.Any(item => item.CellOwner != table)) return false;
            var original = table.ToElement();
            table.ApplyCellChanges(items, update);
            var result = table.ToElement();
            if (original != result)
                history?.RecordExecuted(new ElementSnapshotCommand(table, original, result));
            return true;
        }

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
