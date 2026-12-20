using Reporting.Geometry;
using Reporting.Styling;
using Reporting.Designer.Blazor.Services;

namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class BorderPropertyEditor
{
    [Microsoft.AspNetCore.Components.CascadingParameter]
    private Features.Tablix.TablixSelection? Grid { get; set; }

    [Microsoft.AspNetCore.Components.Parameter] public string? Summary { get; set; }

    private bool IsTableCell => Grid?.Targets.Count > 0;

    private static BorderSide? FirstVisibleSide(Border? b)
    {
        if (b is null)
        {
            return null;
        }
        foreach (var side in new[] { b.Top, b.Right, b.Bottom, b.Left })
        {
            if (side.Style != BorderLineStyle.None)
            {
                return side;
            }
        }
        return b.Top;
    }

    // ── Border / Padding: edit the box uniformly (all four sides the same), matching the previous
    //    hand-coded editors. Cells distinguish no border from the default grid.
    //    The base side is the SAME first-visible side the editor displays — using current.Top instead
    //    would, on a non-uniform border whose Top is None, rebuild every side as None and ERASE the border.
    private Border? WithBorderStyle(Border? current, string? styleName)
    {
        if (string.IsNullOrEmpty(styleName) || !Enum.TryParse<BorderLineStyle>(styleName, out var style) || style == BorderLineStyle.None)
        {
            return IsTableCell && styleName == "None" ? Border.None : null;
        }
        var visible = FirstVisibleSide(current);
        var side = visible is { IsVisible: true } ? visible with { Style = style }
            : new BorderSide(style, Unit.FromPoint(0.5), Color.Black);
        return new Border(side, side, side, side);
    }

    private static Border WithBorderThickness(Border current, double points)
    {
        var side = (FirstVisibleSide(current) ?? current.Top) with { Thickness = Unit.FromPoint(points) };
        return new Border(side, side, side, side);
    }

    private static Border WithBorderColor(Border current, Color color)
    {
        var side = (FirstVisibleSide(current) ?? current.Top) with { Color = color };
        return new Border(side, side, side, side);
    }
}
