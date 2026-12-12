using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Commands;

internal sealed class TransferElementCommand : IDesignerCommand
{
    private readonly ElementViewModel _item;
    private readonly BandViewModel _source;
    private readonly BandViewModel _destination;
    private readonly int _from;
    private readonly int _to;
    private readonly Rectangle _original;
    private readonly Rectangle _updated;

    private TransferElementCommand(ElementViewModel item, BandViewModel source, BandViewModel destination,
        int index, Rectangle updated)
    {
        _item = item;
        _source = source;
        _destination = destination;
        _from = source.Elements.IndexOf(item);
        _to = index;
        _original = item.Bounds;
        _updated = updated;
    }

    public static TransferElementCommand? Create(ReportDefinitionViewModel report, ElementViewModel item,
        BandViewModel destination, int index)
    {
        if (SelectionCommands.IsProtected(item) || !report.Bands.Contains(destination)) return null;
        var source = report.Bands.FirstOrDefault(b => b.Elements.Contains(item));
        if (source is null || index < 0 || index > destination.Elements.Count) return null;
        if (source == destination)
        {
            index = Math.Min(index, destination.Elements.Count - 1);
            return index == source.Elements.IndexOf(item) ? null : new(item, source, destination, index, item.Bounds);
        }

        var area = BandDesignArea.For(report.PageSetup, destination)
            ?? new BandDesignArea(report.PageSetup.ContentWidth, destination.Height);
        if (item.Width.ToMm() > area.Width.ToMm() || item.Height.ToMm() > area.Height.ToMm()) return null;
        return new(item, source, destination, index, area.Fit(item.Bounds));
    }

    public string Description => "Move component";
    public void Execute() => Move(_source, _destination, _to, _updated);
    public void Undo() => Move(_destination, _source, _from, _original);

    private void Move(BandViewModel from, BandViewModel to, int index, Rectangle bounds)
    {
        if (from != to)
        {
            from.RemoveElement(_item);
            _item.Bounds = bounds;
            to.AddElement(_item);
        }
        to.Elements.Move(to.Elements.IndexOf(_item), index);
    }
}
