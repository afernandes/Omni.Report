using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Selection;

/// <summary>Computes positions in selection order without mutating any elements.</summary>
internal static class SelectionGeometry
{
    public static IReadOnlyList<(Unit X, Unit Y)> Positions(
        Arrange.Op operation, IReadOnlyList<Rectangle> bounds, bool useGroupBounds)
    {
        var positions = bounds.Select(item => (item.X, item.Y)).ToArray();
        if (bounds.Count < 2) return positions;

        var horizontal = operation is Arrange.Op.AlignLeft or Arrange.Op.AlignRight
            or Arrange.Op.AlignHCenter or Arrange.Op.DistributeH;
        Unit Start(Rectangle item) => horizontal ? item.X : item.Y;
        Unit Length(Rectangle item) => horizontal ? item.Width : item.Height;
        Unit End(Rectangle item) => Start(item) + Length(item);
        void Place(int index, Unit value) =>
            positions[index] = horizontal ? (value, bounds[index].Y) : (bounds[index].X, value);

        switch (operation)
        {
            case Arrange.Op.AlignLeft or Arrange.Op.AlignTop:
                var start = bounds.Min(Start);
                for (var i = 0; i < bounds.Count; i++) Place(i, start);
                break;
            case Arrange.Op.AlignRight or Arrange.Op.AlignBottom:
                var end = bounds.Max(End);
                for (var i = 0; i < bounds.Count; i++) Place(i, end - Length(bounds[i]));
                break;
            case Arrange.Op.AlignHCenter or Arrange.Op.AlignVCenter:
                // The property panel centers the group. Canvas commands average individual centers.
                var center = useGroupBounds
                    ? (bounds.Min(Start) + bounds.Max(End)) / 2
                    : Unit.FromMm(bounds.Average(item => (Start(item) + Length(item) / 2).ToMm()));
                for (var i = 0; i < bounds.Count; i++) Place(i, center - Length(bounds[i]) / 2);
                break;
            case Arrange.Op.DistributeH or Arrange.Op.DistributeV:
                var order = Enumerable.Range(0, bounds.Count).OrderBy(i => Start(bounds[i])).ToArray();
                var cursor = Start(bounds[order[0]]);
                var span = End(bounds[order[^1]]) - cursor;
                var intervals = order.Length - 1;
                // Preserve integer division in Arrange.Compute and millimeter rounding in canvas commands.
                var gap = useGroupBounds
                    ? new Unit((span.Mils - order.Sum(i => Length(bounds[i]).Mils)) / intervals)
                    : Unit.FromMm((span.ToMm() - order.Sum(i => Length(bounds[i]).ToMm())) / intervals);
                foreach (var index in order)
                {
                    Place(index, cursor);
                    cursor += Length(bounds[index]) + gap;
                }
                break;
        }

        return positions;
    }

    public static Rectangle MatchSize(Rectangle item, Rectangle reference, bool width, bool height) =>
        item with
        {
            Width = width ? reference.Width : item.Width,
            Height = height ? reference.Height : item.Height
        };

    public static Unit Center(Unit available, Unit length) =>
        Unit.FromMm(Math.Max(0, (available.ToMm() - length.ToMm()) / 2));

    public static Unit Offset(Unit start, Unit length, Unit available, double deltaMm) =>
        Unit.FromMm(Math.Clamp(start.ToMm() + deltaMm, 0, Math.Max(0, available.ToMm() - length.ToMm())));
}
