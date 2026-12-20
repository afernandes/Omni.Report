using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TextRotationParityTests
{
    [Theory]
    [InlineData("omni")]
    [InlineData("package")]
    [InlineData("xml")]
    [InlineData("json")]
    public async Task BuildDefinition_RotatedText_PreservesLiteralAndBoundAngles(string format)
    {
        IReportSerializer serializer = format switch
        {
            "omni" => new OmniJsonSerializer(),
            "package" => new OmniPackageSerializer(),
            "xml" => new RepxSerializer(),
            _ => new RepJsonSerializer()
        };
        foreach (var type in new[] { typeof(LabelElement), typeof(TextBoxElement) })
        {
            Assert.Contains(PropertyGridDescriptors.For(type), property => property.Path == "Angle");
        }
        var report = ReportBuilder.Create("Legend")
            .Detail(b => b.Height(60)
                .Label("Amount").Bounds(1, 1, 12, 50).Angle(90)
                .Text("'Region'").Bounds(16, 1, 12, 50).Angle(180).Bind("Angle", "270"))
            .Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var elements = state.Report.Bands.Single(b => b.Kind == DesignerBandKind.Detail).Elements;
        Assert.Equal(90, elements[0].Content.Angle);
        Assert.Equal(180, elements[1].Content.Angle);
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(state.BuildDefinition()));
        var restored = new Report(reopened, report.DataSources);
        var page = Assert.Single((await restored.PaginateAsync()).Pages);
        Assert.Equal(new double[] { 90, 270 }, page.Primitives.OfType<DrawTextPrimitive>().Select(t => t.Style.Angle));
        Assert.Equal((await report.PaginateAsync()).Pages, (await restored.PaginateAsync()).Pages);
    }
}
