using Reporting.Designer.Blazor.Features.Selection;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Commands;

internal sealed class DesignerCommandService
{
    private readonly DesignerState _state;
    private readonly Dictionary<string, Func<Task>> _handlers;
    private readonly Func<bool> _isOutputBusy;
    private readonly Action<string> _unknown;
    private readonly Dictionary<string, IDesignerAction> _extensions;
    public IReadOnlyList<DesignerCommand> Commands { get; }

    public DesignerCommandService(DesignerState state, IReadOnlyList<DesignerCommand> defaults,
        IEnumerable<IDesignerAction> actions, Func<string, string> translate, DesignerCommandBindings bindings,
        Func<bool> isOutputBusy, Action<string> unknown)
    {
        _state = state;
        _unknown = unknown;
        _isOutputBusy = isOutputBusy;
        _handlers = defaults.ToDictionary(c => c.Id, c => bindings.Resolve(c.Id), StringComparer.Ordinal);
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

    public Func<bool>? HasCellSelection { get; init; }

    public bool CanExecute(string id) => (_handlers.ContainsKey(id) || _extensions.ContainsKey(id)) && Reason(id) is null;

    public string? Reason(string id)
    {
        if (_extensions.TryGetValue(id, out var action))
        {
            if (_state.IsPreviewing) return "Return to layout to edit the report.";
            if (_state.SelectedElements.Any(SelectionCommands.IsProtected)) return "Unlock the selection to edit it.";
            return action.UnavailableReason(_state);
        }
        if (_isOutputBusy() && (id == "view.preview" || DesignerCommandCatalog.IsOutputCommand(id)))
            return "Finish the current export or print operation first.";

        var selection = _state.SelectedElements;
        var arrange = id.StartsWith("arrange.", StringComparison.Ordinal);
        if ((arrange || id is "edit.cut" or "edit.copy" or "edit.duplicate" or "edit.lock" or "edit.visibility") &&
            HasCellSelection?.Invoke() == true)
        {
            return "Select table";
        }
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
        if (id is "arrange.group" or "arrange.ungroup") return Groups.GroupCommands.Check(_state, id == "arrange.ungroup");
        if (id == "arrange.enter")
            return selection.Count == 1 && Groups.GroupEdit.CanEnter(selection[0]) ? null : "Select one group.";
        if (arrange && !id.StartsWith("arrange.order.", StringComparison.Ordinal)
            && selection.Any(SelectionLayout.HasBoundGeometry))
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
            "edit.selectall" when (_state.ActiveBand ?? _state.Report.FindBand(DesignerBandKind.Detail)) is not { Elements.Count: > 0 }
                => "The band has no components.",
            "edit.undo" when !_state.History.CanUndo => "Nothing to undo.",
            "edit.redo" when !_state.History.CanRedo => "Nothing to redo.",
            "edit.paste" when _state.Clipboard.Count == 0 => "The clipboard is empty.",
            _ => null
        };
    }

    public Task ExecuteAsync(string id)
    {
        if (Reason(id) is not null) return Task.CompletedTask;
        if (_handlers.TryGetValue(id, out var execute)) return execute();
        if (!_extensions.TryGetValue(id, out var action))
        {
            _unknown(id);
            return Task.CompletedTask;
        }
        if (action.CreateCommand(_state) is { } edit) _state.History.Push(edit);
        return Task.CompletedTask;
    }

    public string? FindShortcut(string shortcut) =>
        Commands.FirstOrDefault(command => string.Equals(command.Shortcut, shortcut, StringComparison.OrdinalIgnoreCase))?.Id;
}
