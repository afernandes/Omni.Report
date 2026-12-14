using Reporting.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Creation;

internal static class DesignerElementFactory
{
    internal static ElementViewModel Create(ReportComponentRegistration registration, Unit x, Unit y)
    {
        var element = ElementViewModel.FromElement(registration.Create());
        element.X = x;
        element.Y = y;
        return element;
    }

    internal static ElementViewModel Create(
        DesignerElementKind kind, Unit x, Unit y, Reporting.Styling.Font? defaultFont)
    {
        // Per-kind creation defaults (size, placeholder text/expression) live on the [ToolboxElement]
        // annotation — see ToolboxCatalog. A new element only needs that one annotation, not edits here.
        var spec = ToolboxCatalog.For(kind);
        var element = new ElementViewModel(kind, Guid.NewGuid().ToString("n"))
        {
            X = x,
            Y = y,
            Width = Unit.FromMm(spec.DefaultWidthMm),
            Height = Unit.FromMm(spec.DefaultHeightMm),
            Text = spec.DefaultText ?? string.Empty,
            Expression = spec.DefaultExpression ?? string.Empty,
        };
        if (element.IsTextStyled && defaultFont is { } font)
        {
            element.FontFamily = font.Family;
            element.FontSize = font.Size;
            element.IsBold = font.Style.HasFlag(Reporting.Styling.FontStyle.Bold);
            element.IsItalic = font.Style.HasFlag(Reporting.Styling.FontStyle.Italic);
            element.IsUnderline = font.Style.HasFlag(Reporting.Styling.FontStyle.Underline);
            element.IsStrikethrough = font.Style.HasFlag(Reporting.Styling.FontStyle.Strikeout);
        }
        return element;
    }
}
