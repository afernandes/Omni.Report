using Reporting.CodeFirst;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class DesignerSectionMapTests
{
    [Fact]
    public async Task BuildDefinition_RepeatedGroupHeaders_PreservesPageCountAndSectionDestinations()
    {
        var items = Enumerable.Range(1, 40).Select(i => new { Branch = i <= 20 ? "East" : "West", Item = i }).ToArray();
        var report = ReportBuilder.Create("Directory")
            .Page(p => p.CustomPaper("Directory", 160, 120).Margins(10))
            .DataSource("Items", items)
            .DetailDataSet("Items")
            .Group("Branch", "Fields.Branch", g => g.RepeatHeader()
                .Header(h => h.Height(18).Text("{Fields.Branch}").At(0, 0).Size(140, 10)
                    .DocumentMapLabel("{Fields.Branch}")))
            .Detail(d => d.Height(10).Text("{Fields.Item}").At(0, 0).Size(100, 9))
            .Build();
        var designer = new DesignerState();
        designer.LoadDefinition(report.Definition);
        var definition = designer.BuildDefinition();
        Assert.True(definition.Groups[0].RepeatHeaderOnNewPage);
        var expected = await report.PaginateAsync();
        var actual = await new Report(definition, report.DataSources).PaginateAsync();
        Assert.Equal(expected.PageCount, actual.PageCount);
        Assert.Equal(expected.GetSections().ToArray(), actual.GetSections().ToArray());
    }
}
