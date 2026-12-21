using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.Features.Groups;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Features.Diagnostics;

internal static class LayoutIssueFix
{
    public static bool CanMove(ReportDefinitionViewModel report, ElementViewModel item) =>
        TryGetArea(report, item) is not null;

    public static BandDesignArea? TryGetArea(ReportDefinitionViewModel report, ElementViewModel item)
    {
        if (SelectionCommands.IsProtected(item) || SelectionEdit.IsBound(item, "Bounds") ||
            GroupEdit.Band(report, item) is not { } band ||
            item.ParentElement is { } parent &&
            (SelectionEdit.IsBound(parent, "Angle") || SelectionEdit.IsBound(parent, "Bounds")))
        {
            return null;
        }

        var area = BandDesignArea.For(report, item) ?? new(report.PageSetup.ContentWidth, band.Height);
        return item.Width <= area.Width && item.Height <= area.Height && !area.Contains(item.Bounds) ? area : null;
    }
}
