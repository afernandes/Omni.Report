using Reporting.Paper;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private bool _pageSetupOpen;

    private void OnOpenPageSetup() => _pageSetupOpen = true;
    private void OnPageSetupApplied(PageSetup setup)
    {
        State.Report.PageSetup = setup;
        _pageSetupOpen = false;
    }
}
