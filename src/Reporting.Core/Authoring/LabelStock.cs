using Reporting.Geometry;
using Reporting.Paper;

namespace Reporting.Authoring;

/// <summary>Reusable label dimensions. The paper, margins and gaps determine the printable cell width.</summary>
public sealed record LabelStock(int Columns, Unit Height, Unit ColumnGap, Unit RowGap, Thickness Margins)
{
    /// <summary>Two columns and seven rows on portrait A4.</summary>
    public static LabelStock TwoBySeven { get; } = new(2, Unit.FromMm(36), Unit.FromMm(3), Unit.FromMm(2), Thickness.Uniform(Unit.FromMm(10)));
    /// <summary>Three columns and eight rows on portrait A4.</summary>
    public static LabelStock ThreeByEight { get; } = new(3, Unit.FromMm(32), Unit.FromMm(3), Unit.FromMm(2), Thickness.Uniform(Unit.FromMm(10)));

    /// <summary>Apply this stock without changing paper size or orientation.</summary>
    public PageSetup Apply(PageSetup page) => page with
    {
        Columns = Columns,
        ColumnSpacing = ColumnGap,
        Margins = Margins,
        Labels = new(Height, RowGap)
    };

    /// <summary>Number of full rows in each column, with no gap after the last label.</summary>
    public static int RowsPerColumn(PageSetup page)
    {
        if (page.IsContinuous || page.Labels is not { } labels || labels.Height <= Unit.Zero ||
            labels.RowSpacing < Unit.Zero || page.ContentHeight < labels.Height || page.GetColumnWidth() <= Unit.Zero)
        {
            return 0;
        }
        return (int)(((long)page.ContentHeight.Mils + labels.RowSpacing.Mils) / ((long)labels.Height.Mils + labels.RowSpacing.Mils));
    }
}
