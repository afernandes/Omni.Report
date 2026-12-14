using System.Collections.ObjectModel;

namespace Reporting.Designer.Blazor.ViewModels;

internal sealed class ParameterChangeCommand(
    ObservableCollection<DesignerParameter> parameters,
    DesignerParameter? before,
    DesignerParameter? after) : IDesignerCommand
{
    private readonly int _index = before is null ? parameters.Count : parameters.IndexOf(before);

    public string Description => before is null ? "Add parameter"
        : after is null ? "Delete parameter" : "Edit parameter";

    public void Execute() => Replace(before, after);
    public void Undo() => Replace(after, before);

    private void Replace(DesignerParameter? previous, DesignerParameter? next)
    {
        if (next is null)
            parameters.RemoveAt(_index);
        else if (previous is null)
            parameters.Insert(_index, next);
        else
            parameters[_index] = next;
    }
}
