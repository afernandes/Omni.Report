using System.Collections.ObjectModel;

namespace Reporting.Designer.Blazor.ViewModels;

internal sealed class SourceChangeCommand(
    ObservableCollection<DesignerDataSource> sources, DesignerDataSource? before, DesignerDataSource? after,
    ObservableCollection<DesignerRelation> relations, DesignerRelation[] updated) : IDesignerCommand
{
    private readonly int _index = before is null ? sources.Count : sources.IndexOf(before);
    private readonly DesignerRelation[] _original = relations.ToArray();

    public string Description => before is null ? "Add data source" : after is null ? "Delete data source" : "Edit data source";

    public void Execute() => Replace(before, after, updated);
    public void Undo() => Replace(after, before, _original);

    private void Replace(DesignerDataSource? previous, DesignerDataSource? next, DesignerRelation[] links)
    {
        if (next is null) sources.RemoveAt(_index);
        else if (previous is null) sources.Insert(_index, next);
        else sources[_index] = next;
        relations.Clear();
        foreach (var link in links) relations.Add(link);
    }
}
