namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private bool _stylesOpen;

    private void OpenStyleManager()
    {
        _stylesOpen = true;
        StateHasChanged();
    }
}
