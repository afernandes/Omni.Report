using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Layout.Primitives;

/// <summary>Physical cell geometry before padding, and its resolved appearance for tabular outputs.</summary>
public sealed record TableCellLayout(Rectangle Bounds, Border Border, Color? Background, Thickness Padding, int RowSpan = 1, int ColumnSpan = 1);
