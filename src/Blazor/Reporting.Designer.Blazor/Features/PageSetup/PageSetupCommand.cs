using Reporting.Designer.Blazor.ViewModels;
using Reporting.Paper;

namespace Reporting.Designer.Blazor.Components;

internal sealed class PageSetupCommand(ReportDefinitionViewModel report, PageSetup setup, WatermarkPolicy? policy) : IDesignerCommand
{
    private readonly PageSetup _before = report.PageSetup;
    private readonly WatermarkPolicy? _previous = report.Watermarks;
    public string Description => "Page setup";
    public void Execute() => Set(setup, policy);
    public void Undo() => Set(_before, _previous);

    private void Set(PageSetup paper, WatermarkPolicy? marks)
    {
        report.Watermarks = marks;
        report.PageSetup = paper;
    }
}
