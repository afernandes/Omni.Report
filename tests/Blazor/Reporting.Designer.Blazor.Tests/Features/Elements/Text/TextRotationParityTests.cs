using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class TextRotationParityTests
{
    [Theory]
    [InlineData("omni")]
    [InlineData("package")]
    public async Task BuildDefinition_NestedContainer_PreservesLocalAnglesAndBindings(string format)
    {
        IReportSerializer serializer = format == "omni" ? new OmniJsonSerializer() : new OmniPackageSerializer();
        var report = ReportBuilder.Create("Container").Detail(b => b.Height(90)
            .Rectangle(group => group.Rectangle(inner => inner.Label("Item").Bounds(1, 2, 10, 5))
                .Bounds(2, 3, 15, 20).Angle(180).Bind("Angle", "270"))
            .Bounds(4, 5, 30, 60).Angle(90)).Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var parent = Assert.Single(state.Report.Bands.Single(b => b.Kind == DesignerBandKind.Detail).Elements);
        Assert.Equal(90, parent.Content.Angle);
        Assert.Equal(180, Assert.Single(parent.Children).Content.Angle);
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(state.BuildDefinition()));
        var restored = new Report(reopened, report.DataSources);
        var pages = (await restored.PaginateAsync()).Pages;
        Assert.Equal((await report.PaginateAsync()).Pages, pages);
        using var stream = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Frame", new(pages)), stream);
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream, new RepDocLimits { MaxMaterializedBytes = 1 });
        Assert.Equal(Assert.Single(pages).Primitives, package.GetPage(0).Primitives);
        Assert.Equal(0, Assert.Single(Assert.Single(pages).Primitives.OfType<DrawTextPrimitive>()).Style.Angle);
    }

    [Theory]
    [InlineData("omni")]
    [InlineData("package")]
    [InlineData("xml")]
    [InlineData("json")]
    public async Task BuildDefinition_RotatedSymbols_PreservesAnglesAndBindings(string format)
    {
        IReportSerializer serializer = format switch
        {
            "omni" => new OmniJsonSerializer(),
            "package" => new OmniPackageSerializer(),
            "xml" => new RepxSerializer(),
            _ => new RepJsonSerializer()
        };
        var report = ReportBuilder.Create("Symbols").Detail(b => b.Height(90)
            .Image(bytes: [1, 2, 3]).Bounds(1, 1, 30, 20).Angle(180)
            .Barcode("'OMNI'").Bounds(40, 1, 20, 80).Angle(90)
            .Barcode("'Shelf'", BarcodeSymbology.QrCode).Bounds(65, 1, 35, 35).Angle(270).Bind("Angle", "90"))
            .Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var elements = state.Report.Bands.Single(b => b.Kind == DesignerBandKind.Detail).Elements;
        Assert.Equal([180d, 90d, 270d], elements.Select(e => e.Content.Angle).ToArray());
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(state.BuildDefinition()));
        var restored = new Report(reopened, report.DataSources);
        Assert.Equal((await report.PaginateAsync()).Pages, (await restored.PaginateAsync()).Pages);
    }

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
                .Label("Angle").Bounds(1, 1, 50, 12).Angle(35.5)
                .Label("Amount").Bounds(1, 1, 12, 50).Angle(90)
                .Text("'Region'").Bounds(16, 1, 12, 50).Angle(180).Bind("Angle", "270")
                .Text(t => t.Literal("Order ").Literal("Total", r => r.Bold())).Bounds(32, 1, 15, 50).Angle(90))
            .Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var elements = state.Report.Bands.Single(b => b.Kind == DesignerBandKind.Detail).Elements;
        Assert.Equal(35.5, elements[0].Content.Angle);
        Assert.Equal(90, elements[1].Content.Angle);
        Assert.Equal(180, elements[2].Content.Angle);
        Assert.True(elements[3].Content.IsFormatted);
        Assert.Equal(90, elements[3].Content.Angle);
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(state.BuildDefinition()));
        var restored = new Report(reopened, report.DataSources);
        var page = Assert.Single((await restored.PaginateAsync()).Pages);
        Assert.Equal(new double[] { 35.5, 90, 270, 90 }, page.Primitives.OfType<DrawTextPrimitive>().Select(t => t.Style.Angle));
        Assert.Equal((await report.PaginateAsync()).Pages, (await restored.PaginateAsync()).Pages);
    }
}
