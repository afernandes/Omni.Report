using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Styling;

namespace Reporting.Samples.BlazorServer.Components.Pages;

public partial class DesignerPage
{
    private static readonly ReportThemeCatalog SampleThemes = new("demo",
    [
        CreateTheme("Ocean", "1", "#D2F4F6"),
        CreateTheme("Ocean", "2", "#B6D9FF"),
        CreateTheme("Sunrise", "1", "#FFE2A6")
    ]);

    private static ReportTheme CreateTheme(string name, string version, string color)
    {
        var fill = Color.FromHex(color);
        var theme = Sample35_Receivables.Theme(name, version, fill);
        return new ReportTheme(name, version, theme.Styles.SetItem("titulo", new Style(BackgroundColor: fill)));
    }
}
