using Reporting.Designer.Blazor.Features.Selection;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>
/// Positional align / distribute for a multi-selection — the classic design-tool operation that moves the
/// selected elements relative to each other (NOT text alignment). Pure geometry over the elements' bounds, so it
/// unit-tests directly; the UI applies the returned positions to each element's <see cref="Rectangle.X"/>/Y.
/// </summary>
public static partial class Arrange
{

    /// <summary>Computes the new top-left (X, Y) for each input element (same order). Elements with fewer than two
    /// items, or unchanged axes, keep their current position.</summary>
    public static IReadOnlyList<(Unit X, Unit Y)> Compute(Op op, IReadOnlyList<Rectangle> bounds) =>
        SelectionGeometry.Positions(op, bounds, useGroupBounds: true);
}
