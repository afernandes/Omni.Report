using Reporting.Geometry;

namespace Reporting.Paper;

/// <summary>Physical height of a detail label and the empty space between labels in the same column.</summary>
public sealed record LabelLayout(Unit Height, Unit RowSpacing);
