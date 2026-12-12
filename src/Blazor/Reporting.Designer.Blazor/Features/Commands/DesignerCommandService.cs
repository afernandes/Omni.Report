using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Commands;

internal sealed class DesignerCommandService
{
    private readonly DesignerState _state;
    private readonly Func<string, Task> _run;
    private readonly Dictionary<string, IDesignerAction> _extensions;
    public IReadOnlyList<DesignerCommand> Commands { get; }

    public DesignerCommandService(DesignerState state, IReadOnlyList<DesignerCommand> defaults,
        IEnumerable<IDesignerAction> actions, Func<string, string> translate, Func<string, Task> run)
    {
        _state = state;
        _run = run;
        _extensions = actions.ToDictionary(a => a.Command.Id, StringComparer.Ordinal);
        var commands = defaults.ToList();
        foreach (var action in _extensions.Values)
        {
            var command = action.Command;
            if (!DesignerCommandCatalog.Menus.Contains(command.Menu) || string.IsNullOrWhiteSpace(command.Id)
                || commands.Any(c => c.Id == command.Id || (command.Shortcut is not null &&
                    string.Equals(c.Shortcut, command.Shortcut, StringComparison.OrdinalIgnoreCase))))
            {
                throw new InvalidOperationException($"Invalid or conflicting designer command '{command.Id}'.");
            }
            commands.Add(command with { Title = translate(command.Title) });
        }
        Commands = commands.Select(c => c with
        {
            DisabledReason = () => Reason(c.Id) is { } message ? translate(message) : null
        }).ToArray();
    }

    public string? Reason(string id)
    {
        if (_extensions.TryGetValue(id, out var action))
        {
            if (_state.IsPreviewing) return "Return to layout to edit the report.";
            if (_state.SelectedElements.Any(SelectionCommands.IsProtected)) return "Unlock the selection to edit it.";
            return action.UnavailableReason(_state);
        }
        var selection = _state.SelectedElements;
        var arrange = id.StartsWith("arrange.", StringComparison.Ordinal);
        var needsSelection = arrange || id is "edit.component" or "edit.expression" or "edit.lock" or "edit.visibility" or "view.fitselection" or "edit.delete" or "edit.cut" or "edit.copy" or "edit.duplicate";
        if (_state.IsPreviewing && (needsSelection || id.StartsWith("edit.", StringComparison.Ordinal)
            || id.StartsWith("insert.", StringComparison.Ordinal)))
        {
            return "Return to layout to edit the report.";
        }
        if (needsSelection && selection.Count == 0) return "Select a component first.";
        if (id is "edit.component" or "edit.expression" && selection.Count != 1) return "Select one component.";
        if (id == "edit.visibility" && selection.Any(item => Formatting.SelectionEdit.IsBound(item, "Visible"))) return "Edit the expression first";
        if (needsSelection && id is not ("edit.copy" or "edit.lock" or "view.fitselection") && selection.Any(SelectionCommands.IsProtected))
        {
            return "Unlock the selection to edit it.";
        }
        if (arrange && !id.StartsWith("arrange.order.", StringComparison.Ordinal)
            && selection.Any(item => Formatting.SelectionEdit.IsBound(item, "Bounds")))
        {
            return "Edit the expression first";
        }
        if (arrange && !id.StartsWith("arrange.order.", StringComparison.Ordinal) && !id.StartsWith("arrange.band.", StringComparison.Ordinal))
        {
            if (id.StartsWith("arrange.distribute.", StringComparison.Ordinal) && selection.Count < 3)
            {
                return "Select at least three components.";
            }
            if (selection.Count < 2) return "Select at least two components.";
        }
        return id switch
        {
            "edit.undo" when !_state.History.CanUndo => "Nothing to undo.",
            "edit.redo" when !_state.History.CanRedo => "Nothing to redo.",
            "edit.paste" when _state.Clipboard.Count == 0 => "The clipboard is empty.",
            _ => null
        };
    }

    public Task ExecuteAsync(string id)
    {
        if (Reason(id) is not null) return Task.CompletedTask;
        if (!_extensions.TryGetValue(id, out var action)) return _run(id);
        if (action.CreateCommand(_state) is { } edit) _state.History.Push(edit);
        return Task.CompletedTask;
    }

    public string? FindShortcut(string shortcut) =>
        Commands.FirstOrDefault(command => string.Equals(command.Shortcut, shortcut, StringComparison.OrdinalIgnoreCase))?.Id;
}
