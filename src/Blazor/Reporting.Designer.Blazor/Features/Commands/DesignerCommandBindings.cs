using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Commands;

/// <summary>Per-designer bindings. Resolve the current selection and history at execution time.</summary>
internal sealed class DesignerCommandBindings
{
    private readonly Dictionary<string, Func<Task>> _handlers = new(StringComparer.Ordinal);

    public void BindAsync(string id, Func<Task> execute) => _handlers.Add(id, execute);

    public void Bind(string id, Action execute) => BindAsync(id, () =>
    {
        execute();
        return Task.CompletedTask;
    });

    public void BindSelection(DesignerState state, SelectionCommands selection, Func<Task<bool>> flushCode, Func<bool>? clearCells = null)
    {
        BindAsync("edit.undo", () => ChangeHistoryAsync(undo: true));
        BindAsync("edit.redo", () => ChangeHistoryAsync(undo: false));
        Bind("edit.cut", () => selection.Delete(cut: true));
        Bind("edit.copy", selection.Copy);
        Bind("edit.paste", () => selection.Paste());
        Bind("edit.delete", () =>
        {
            if (clearCells?.Invoke() != true) selection.Delete();
        });
        Bind("edit.duplicate", () => selection.Paste(duplicate: true));
        Bind("edit.selectall", () =>
        {
            var band = state.ActiveBand ?? state.Report.FindBand(DesignerBandKind.Detail);
            if (band is not null) state.SelectMany(state.EditingGroup?.Children ?? band.Elements);
        });
        Bind("arrange.group", () => Groups.GroupCommands.Apply(state, false));
        Bind("arrange.ungroup", () => Groups.GroupCommands.Apply(state, true));
        Bind("arrange.enter", () => state.EnterGroup(state.SelectedElement));
        Bind("arrange.align.left", () => selection.Layout.Align(Arrange.Op.AlignLeft, "Align Left"));
        Bind("arrange.align.centerh", () => selection.Layout.Align(Arrange.Op.AlignHCenter, "Align CenterH"));
        Bind("arrange.align.right", () => selection.Layout.Align(Arrange.Op.AlignRight, "Align Right"));
        Bind("arrange.align.top", () => selection.Layout.Align(Arrange.Op.AlignTop, "Align Top"));
        Bind("arrange.align.middlev", () => selection.Layout.Align(Arrange.Op.AlignVCenter, "Align MiddleV"));
        Bind("arrange.align.bottom", () => selection.Layout.Align(Arrange.Op.AlignBottom, "Align Bottom"));
        Bind("arrange.distribute.h", () => selection.Layout.Align(Arrange.Op.DistributeH, "Align DistributeH"));
        Bind("arrange.distribute.v", () => selection.Layout.Align(Arrange.Op.DistributeV, "Align DistributeV"));
        Bind("arrange.size.width", () => selection.Layout.MatchSize(true, false, "Align SameWidth"));
        Bind("arrange.size.height", () => selection.Layout.MatchSize(false, true, "Align SameHeight"));
        Bind("arrange.size.both", () => selection.Layout.MatchSize(true, true, "Align SameBoth"));
        Bind("arrange.band.horizontal", () => selection.Layout.Center(horizontal: true));
        Bind("arrange.band.vertical", () => selection.Layout.Center(horizontal: false));
        Bind("arrange.order.front", () => selection.Order(1, toEdge: true));
        Bind("arrange.order.forward", () => selection.Order(1));
        Bind("arrange.order.backward", () => selection.Order(-1));
        Bind("arrange.order.back", () => selection.Order(-1, toEdge: true));

        async Task ChangeHistoryAsync(bool undo)
        {
            if (!await flushCode()) return;
            if (undo) state.History.Undo();
            else state.History.Redo();
        }
    }

    public void BindToolbox(Action<DesignerElementKind> insert)
    {
        foreach (var item in ToolboxCatalog.Groups.SelectMany(group => group.Items))
            Bind(DesignerCommandCatalog.InsertId(item.Kind), () => insert(item.Kind));
    }

    public Func<Task> Resolve(string id) => _handlers.TryGetValue(id, out var handler)
        ? handler
        : throw new InvalidOperationException($"Missing handler for designer command '{id}'.");
}
