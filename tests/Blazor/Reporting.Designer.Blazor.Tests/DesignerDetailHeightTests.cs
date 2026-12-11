using Reporting.CodeFirst;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class DesignerDetailHeightTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task BuildDefinition_EditedHeightBinding_PreservesFlagsAndTestsSelectedRecord(bool grow, bool shrink)
    {
        var report = ReportBuilder.Create("Dispatch")
            .DataSource("Items", new[] { new { Size = 1 }, new { Size = 2 } })
            .DetailDataSet("Items")
            .Detail(band => band.Height(8).Height("Fields.Size").CanGrow(grow).CanShrink(shrink)
                .Text("{Fields.Size}").Bounds(0, 0, 20, 4).ElementCanGrow().ElementCanShrink())
            .Build();
        var designer = new DesignerState();
        designer.LoadDefinition(report.Definition);
        var band = designer.Report.Bands.Single(candidate => candidate.Kind == DesignerBandKind.Detail);
        Assert.Equal("Fields.Size", band.PropertyExpressions["Height"]);
        Assert.Equal(grow, band.CanGrow);
        Assert.Equal(shrink, band.CanShrink);
        band.SetExpression("Height", "Fields.Size * 25.4");
        var format = new RepxSerializer();
        var definition = format.LoadFromBytes(format.SaveToBytes(designer.BuildDefinition()));
        Assert.Equal(Unit.FromMm(8), definition.Detail.Height);
        Assert.Equal(grow, definition.Detail.CanGrow);
        Assert.Equal(shrink, definition.Detail.CanShrink);
        var text = Assert.IsType<TextBoxElement>(Assert.Single(definition.Detail.Elements));
        Assert.True(text.CanGrow);
        Assert.True(text.CanShrink);

        var request = new PaginationRequest { Definition = definition, DataSources = report.DataSources };
        var result = await new ReportPaginator().TestDetailHeightAsync(request, recordIndex: 1);
        Assert.Equal(2, result.Records.Count);
        Assert.Equal("50.8 mm", result.Value?.Replace(',', '.'));
        var page = Assert.Single((await new ReportPaginator().PaginateAsync(request)).Pages);
        var rows = page.Primitives.OfType<DrawTextPrimitive>().ToArray();
        var pitch = rows[1].Bounds.Y - rows[0].Bounds.Y;
        if (shrink)
        {
            Assert.True(pitch < Unit.FromMm(25.4));
        }
        else
        {
            Assert.Equal(Unit.FromMm(25.4), pitch);
        }
    }
}
