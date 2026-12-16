using Reporting.CodeFirst;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>One dispatch per page, grouped into ten routes through document-map labels.</summary>
public static class Sample22_DispatchRegister
{
    public static Report Build() => Build(10);

    public static Report BuildLarge() => Build(100);

    private static Report Build(int stopsPerRoute)
    {
        string[] routes = ["North", "Northeast", "East", "Southeast", "South", "Southwest", "West", "Northwest", "Central", "Uptown"];
        var dispatches = Enumerable.Range(0, routes.Length * stopsPerRoute).Select(i => new
        {
            Route = routes[i / stopsPerRoute],
            Reference = $"DS-{i + 1:D4}",
            Stop = $"{i % stopsPerRoute + 1} of {stopsPerRoute}",
        });
        return ReportBuilder.Create("Dispatch register")
            .Page(p => p.CustomPaper("Dispatch slip", 160, 85).Margins(8))
            .DataSource("Dispatches", dispatches)
            .DetailDataSet("Dispatches")
            .Detail(d => d.Height(60)
                .Label("DISPATCH REGISTER").At(0, 0).Size(120, 5).Bold().Color(Color.FromHex("#36596D"))
                .Text("{Fields.Route} route").At(0, 8).Size(120, 11).Font("Arial", 19, FontStyle.Bold)
                    .DocumentMapLabel("{Fields.Route}")
                .Line().From(0, 24).To(144, 24).Thickness(0.3)
                .Label("Dispatch").At(0, 30).Size(65, 6)
                .Label("Stop on route").At(76, 30).Size(65, 6)
                .Text("{Fields.Reference}").At(0, 39).Size(65, 9).Bold()
                .Text("{Fields.Stop}").At(76, 39).Size(65, 9))
            .Build();
    }
}
