namespace Reporting.Designer.Blazor.ComponentEditing;

public partial class ChartEditorSection
{
    private readonly string _fields = $"series-{Guid.NewGuid():N}";

    private void AddSeries()
    {
        var series = Context.Element.ChartSeries;
        var index = series.Count + 1;
        while (series.Any(item => item.Name == T("Series {0}", index))) index++;
        series.Add(new() { Name = T("Series {0}", index) });
    }
}
