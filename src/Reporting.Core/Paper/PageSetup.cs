using Reporting.Geometry;

namespace Reporting.Paper;

/// <summary>Page layout for a report: paper size, orientation, margins, and multi-column flow.</summary>
/// <param name="Paper">The physical sheet.</param>
/// <param name="Orientation">Whether the sheet is rotated.</param>
/// <param name="Margins">Space reserved on each side; content is laid out inside them.</param>
/// <param name="Columns">Number of newspaper-style columns the content flows through. 1 = single column.</param>
/// <param name="ColumnSpacing">Gutter between adjacent columns. Ignored when <paramref name="Columns"/> is 1.</param>
public sealed record PageSetup(
    PaperSize Paper,
    Orientation Orientation = Orientation.Portrait,
    Thickness Margins = default,
    int Columns = 1,
    Unit ColumnSpacing = default) : PhysicalPageSetup(Paper, Orientation, Margins)
{
    /// <summary>Optional fixed stock for detail records. Width follows the page columns.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public LabelLayout? Labels { get; init; }

    /// <summary>Returns the printable width of one column, rounded down to whole mils.</summary>
    public Unit GetColumnWidth()
    {
        int count = IsContinuous ? 1 : Math.Max(1, Columns);
        long available = (long)PageWidth.Mils - Margins.Left.Mils - Margins.Right.Mils
            - (long)ColumnSpacing.Mils * (count - 1);
        return new Unit((int)Math.Clamp(available / count, 0, int.MaxValue));
    }

    /// <summary>A4 portrait with the standard physical margins and a single column.</summary>
    public static new readonly PageSetup A4Portrait = FromPhysical(PhysicalPageSetup.A4Portrait);

    /// <summary>Preserves an existing flow configuration or supplies single-column defaults.</summary>
    public static PageSetup FromPhysical(PhysicalPageSetup page) =>
        page as PageSetup ?? new PageSetup(page.Paper, page.Orientation, page.Margins)
        {
            Form = page.Form,
            Watermark = page.Watermark
        };
}
