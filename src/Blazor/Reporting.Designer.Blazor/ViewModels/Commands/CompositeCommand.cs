using Reporting.Geometry;
namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Groups several commands into ONE undoable unit — e.g. a multi-element align / distribute /
/// same-size operation that must revert in a single Ctrl+Z. Execute applies them in order; Undo reverts
/// in reverse order. Pushing this is how multi-element toolbar operations stay undoable.</summary>
public sealed class CompositeCommand : IDesignerCommand
{
    private readonly IReadOnlyList<IDesignerCommand> _commands;

    public CompositeCommand(string description, IReadOnlyList<IDesignerCommand> commands)
    {
        Description = description;
        _commands = commands.ToArray();
    }

    public string Description { get; }

    public void Execute()
    {
        var completed = 0;
        try
        {
            for (; completed < _commands.Count; completed++) _commands[completed].Execute();
        }
        catch
        {
            while (completed > 0) _commands[--completed].Undo();
            throw;
        }
    }

    public void Undo()
    {
        var index = _commands.Count - 1;
        try
        {
            for (; index >= 0; index--) _commands[index].Undo();
        }
        catch
        {
            while (++index < _commands.Count) _commands[index].Execute();
            throw;
        }
    }
}
