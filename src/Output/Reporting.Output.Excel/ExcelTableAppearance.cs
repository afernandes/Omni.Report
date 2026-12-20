using ClosedXML.Excel;
using Reporting.Layout.Primitives;
using Reporting.Layout.Tabular;
using Reporting.Styling;

namespace Reporting.Output.Excel;

internal static class ExcelTableAppearance
{
    public static void Apply(IXLWorksheet sheet, LayoutPrimitiveGrid grid, CancellationToken token)
    {
        for (int row = 0; row < grid.Rows.Count; row++)
        {
            token.ThrowIfCancellationRequested();
            var current = grid.Rows[row];
            double height = 0;
            foreach (var (column, source) in current.Sources)
            {
                if (source.TableCell is not { } layout)
                {
                    if (current.Kind == RowKind.Detail)
                    {
                        ApplyText(sheet.Cell(row + 1, column + 1).Style, source.Style);
                    }
                    continue;
                }
                if (layout.RowSpan == 1) height = Math.Max(height, layout.Bounds.Height.ToPoints());
                var range = CellRange(sheet, grid, row, column, layout);
                var style = range.Style;
                var text = source.Style;
                ApplyText(style, text);
                if (layout.Background is { A: > 0 } fill) style.Fill.BackgroundColor = Rgb(fill);
                if (layout.Padding != default && text.HorizontalAlignment is HorizontalAlignment.Left or HorizontalAlignment.Right)
                {
                    var inset = text.HorizontalAlignment == HorizontalAlignment.Left ? layout.Padding.Left : layout.Padding.Right;
                    style.Alignment.Indent = Math.Clamp((int)Math.Round(inset.ToPoints() / 9), 0, 250);
                }
                ApplyBorder(style.Border, layout.Border);
            }
            if (height > 0) sheet.Row(row + 1).Height = Math.Min(409, height);
        }
    }

    private static IXLRange CellRange(IXLWorksheet sheet, LayoutPrimitiveGrid grid, int row, int column, TableCellLayout layout)
    {
        int lastRow = row;
        int lastColumn = column;
        while (lastColumn + 1 < grid.ColumnCount && lastColumn - column + 1 < layout.ColumnSpan &&
            grid.ColumnXs[lastColumn + 1] < layout.Bounds.Right.Mils - 1)
        {
            lastColumn++;
        }
        while (lastRow + 1 < grid.Rows.Count && lastRow - row + 1 < layout.RowSpan &&
            grid.Rows[lastRow + 1].PageIndex == grid.Rows[row].PageIndex &&
            grid.Rows[lastRow + 1].Y - grid.Rows[row].Y < layout.Bounds.Height)
        {
            lastRow++;
        }
        // The worksheet may contain unrelated controls. Never merge over another value.
        for (int r = row; r <= lastRow; r++)
        {
            for (int c = column; c <= lastColumn; c++)
            {
                if ((r != row || c != column) && grid.Rows[r].Cells.ContainsKey(c))
                    return sheet.Cell(row + 1, column + 1).AsRange();
            }
        }
        var range = sheet.Range(row + 1, column + 1, lastRow + 1, lastColumn + 1);
        if (lastRow != row || lastColumn != column) range.Merge();
        return range;
    }

    private static XLColor Rgb(Color color) => XLColor.FromArgb(color.R, color.G, color.B);

    private static XLBorderStyleValues Line(BorderSide side) => !side.IsVisible ? XLBorderStyleValues.None : side.Style switch
    {
        BorderLineStyle.Dashed => XLBorderStyleValues.Dashed,
        BorderLineStyle.Dotted => XLBorderStyleValues.Dotted,
        BorderLineStyle.DashDot => XLBorderStyleValues.DashDot,
        BorderLineStyle.Double => XLBorderStyleValues.Double,
        _ when side.Thickness.ToPoints() >= 2 => XLBorderStyleValues.Thick,
        _ when side.Thickness.ToPoints() >= 1 => XLBorderStyleValues.Medium,
        _ => XLBorderStyleValues.Thin
    };

    private static void ApplyBorder(IXLBorder target, Border border)
    {
        target.LeftBorder = Line(border.Left);
        target.RightBorder = Line(border.Right);
        target.TopBorder = Line(border.Top);
        target.BottomBorder = Line(border.Bottom);
        if (border.Left.IsVisible) target.LeftBorderColor = Rgb(border.Left.Color);
        if (border.Right.IsVisible) target.RightBorderColor = Rgb(border.Right.Color);
        if (border.Top.IsVisible) target.TopBorderColor = Rgb(border.Top.Color);
        if (border.Bottom.IsVisible) target.BottomBorderColor = Rgb(border.Bottom.Color);
    }

    private static void ApplyText(IXLStyle style, Reporting.Rendering.TextStyle text)
    {
        style.Font.FontName = text.Font.Family;
        style.Font.FontSize = text.Font.Size;
        style.Font.Bold = text.Font.Style.HasFlag(FontStyle.Bold);
        style.Font.Italic = text.Font.Style.HasFlag(FontStyle.Italic);
        style.Font.Strikethrough = text.Font.Style.HasFlag(FontStyle.Strikeout);
        style.Font.Underline = text.Font.Style.HasFlag(FontStyle.Underline)
            ? XLFontUnderlineValues.Single : XLFontUnderlineValues.None;
        style.Font.FontColor = Rgb(text.ForeColor);
        style.Alignment.WrapText = text.WordWrap;
        style.Alignment.Horizontal = text.HorizontalAlignment switch
        {
            HorizontalAlignment.Right => XLAlignmentHorizontalValues.Right,
            HorizontalAlignment.Center => XLAlignmentHorizontalValues.Center,
            HorizontalAlignment.Justify => XLAlignmentHorizontalValues.Justify,
            _ => XLAlignmentHorizontalValues.Left
        };
        style.Alignment.Vertical = text.VerticalAlignment switch
        {
            VerticalAlignment.Top => XLAlignmentVerticalValues.Top,
            VerticalAlignment.Bottom => XLAlignmentVerticalValues.Bottom,
            _ => XLAlignmentVerticalValues.Center
        };
    }
}
