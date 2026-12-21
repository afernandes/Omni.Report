using Reporting.Layout.Analysis;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class ContainerDiagnosticsTests
{
    [Theory]
    [InlineData(30, 0, true)]
    [InlineData(30, 90, false)]
    [InlineData(30, 180, true)]
    [InlineData(30, 270, false)]
    [InlineData(60, 0, false)]
    [InlineData(60, 90, true)]
    [InlineData(60, 180, false)]
    [InlineData(60, 270, true)]
    public async Task Analyze_NestedQuarterTurns_MatchesRenderedClip(int width, int angle, bool clipped)
    {
        var report = ReportBuilder.Create("Area").Detail(b => b.Height(80)
            .Rectangle(outer => outer.Rectangle(c => c.Label("Label").Bounds(0, 0, 45, 5))
                .Bounds(3, 2, width, 90 - width).Angle(angle))
            .Bounds(5, 3, 70, 75).Angle(270)).Build();

        var issues = new ReportAnalyzer().Analyze(report.Definition).Where(i => i.Code == "AREA001").ToList();
        var actual = (await report.PaginateAsync()).Diagnostics.Where(i => i.Code == "AREA002").ToList();
        Assert.Equal(clipped ? 1 : 0, issues.Count);
        Assert.Equal(issues.Count, actual.Count);
        if (clipped) Assert.Equal(issues[0].ElementId, actual[0].Feature);
    }

    [Theory]
    [InlineData(90, false)]
    [InlineData(180, true)]
    public async Task PaginateAsync_BoundAngle_UsesEvaluatedFrameOncePerChild(int turn, bool clipped)
    {
        var report = ReportBuilder.Create("Boxes")
            .DataSource("Boxes", new[] { new { Turn = 90 }, new { Turn = turn }, new { Turn = turn } })
            .DetailDataSet("Boxes")
            .Detail(b => b.Height(70).Rectangle(c => c.Label("Label").Bounds(0, 0, 45, 5))
                .Bounds(0, 0, 30, 60).Bind("Angle", "Fields.Turn")).Build();

        Assert.DoesNotContain(new ReportAnalyzer().Analyze(report.Definition), i => i.Code == "AREA001");
        Assert.Equal(clipped ? 1 : 0, (await report.PaginateAsync()).Diagnostics.Count(i => i.Code == "AREA002"));
    }

    [Fact]
    public async Task PaginateAsync_HiddenParent_SkipsClippedDescendants()
    {
        var report = ReportBuilder.Create("Hidden").Detail(b => b.Height(70)
            .Rectangle(c => c.Label("Hidden").Bounds(0, 0, 45, 5))
            .Bounds(0, 0, 60, 30).Angle(90).Visible(false)).Build();

        Assert.DoesNotContain(new ReportAnalyzer().Analyze(report.Definition), i => i.Code == "AREA001");
        Assert.DoesNotContain((await report.PaginateAsync()).Diagnostics, i => i.Code == "AREA002");
    }

    [Theory]
    [InlineData("20", true)]
    [InlineData("50", false)]
    public async Task PaginateAsync_BoundHeight_ResolvesRotatedWidth(string height, bool clipped)
    {
        var report = ReportBuilder.Create("Dimensions").Detail(b => b.Height(70)
            .Rectangle(c => c.Label("Item").Bounds(0, 0, 45, 5))
            .Bounds(0, 0, 60, 30).Angle(90).Bind("Bounds.Height", height)).Build();

        Assert.DoesNotContain(new ReportAnalyzer().Analyze(report.Definition), i => i.Code == "AREA001");
        Assert.Equal(clipped, (await report.PaginateAsync()).Diagnostics.Any(i => i.Code == "AREA002"));
    }

    [Fact]
    public async Task PaginateAsync_ResizingText_UsesMeasuredHeight()
    {
        var report = ReportBuilder.Create("Height").Detail(b => b.Height(60)
            .Rectangle(c => c.Text("'Short'").Bounds(0, 0, 40, 25).ElementCanShrink()
                .Text("'" + new string('W', 250) + "'").Bounds(0, 10, 40, 3).ElementCanGrow())
            .Bounds(0, 0, 15, 40).Angle(90)).Build();

        Assert.DoesNotContain(new ReportAnalyzer().Analyze(report.Definition), i => i.Code == "AREA001");
        Assert.Single((await report.PaginateAsync()).Diagnostics, i => i.Code == "AREA002");
    }
}
