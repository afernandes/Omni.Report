using Bunit;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Output.Pdf;
using Reporting.Styling;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ElementLineTests : BunitContext
{
    private static readonly BorderSide Stroke = new(BorderLineStyle.Dashed, 1.Mm(), Color.FromHex("#2674AD"));

    [Theory]
    [InlineData(LineDirection.Horizontal, 0, 50, 100, 50)]
    [InlineData(LineDirection.Vertical, 50, 0, 50, 100)]
    [InlineData(LineDirection.TopLeftToBottomRight, 0, 0, 100, 100)]
    [InlineData(LineDirection.BottomLeftToTopRight, 0, 100, 100, 0)]
    public async Task Paginate_ResizedLine_MatchesCanvasEndpoints(LineDirection direction, int x1, int y1, int x2, int y2)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var report = ReportBuilder.Create("Lines").Detail(b => b.Height(30).Line()
            .From(2, 3).To(32, 13).Direction(direction)).Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var item = Assert.Single(state.Report.FindBand(DesignerBandKind.Detail)!.Elements);
        var initial = item.Bounds;
        state.History.Push(new MoveElementCommand(item, 4.Mm(), 5.Mm()));
        state.History.Push(new ResizeElementCommand(item, 40.Mm(), 12.Mm()));
        state.History.Undo();
        state.History.Undo();
        Assert.Equal(initial, item.Bounds);
        state.History.Redo();
        state.History.Redo();
        Assert.Equal(new Rectangle(4.Mm(), 5.Mm(), 40.Mm(), 12.Mm()), item.Bounds);
        var definition = state.BuildDefinition();
        var pages = await new Report(definition, report.DataSources).PaginateAsync();
        var line = Assert.Single(Assert.Single(pages.Pages).Primitives.OfType<DrawLinePrimitive>());
        var bounds = line.Bounds;
        Assert.Equal(new Point(bounds.X + bounds.Width * x1 / 100, bounds.Y + bounds.Height * y1 / 100), line.From);
        Assert.Equal(new Point(bounds.X + bounds.Width * x2 / 100, bounds.Y + bounds.Height * y2 / 100), line.To);

        var canvas = Render<BandCanvas>(p => p.Add(c => c.Report, state.Report));
        var path = canvas.Find(".el-content svg line");
        Assert.Equal($"{x1}%", path.GetAttribute("x1"));
        Assert.Equal($"{y1}%", path.GetAttribute("y1"));
        Assert.Equal($"{x2}%", path.GetAttribute("x2"));
        Assert.Equal($"{y2}%", path.GetAttribute("y2"));
    }

    [Theory]
    [InlineData(0, 12, "x1", "x2")]
    [InlineData(30, 0, "y1", "y2")]
    public void Render_CollapsedAxis_CentersStrokeWithoutChangingBounds(int width, int height, string start, string end)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var state = new DesignerState();
        var bounds = new Rectangle(2.Mm(), 3.Mm(), width.Mm(), height.Mm());
        var item = ElementViewModel.FromElement(new LineElement
        {
            Bounds = bounds,
            Direction = LineDirection.BottomLeftToTopRight,
            Pen = Stroke
        });
        state.Report.FindBand(DesignerBandKind.Detail)!.Elements.Add(item);

        var canvas = Render<BandCanvas>(p => p.Add(c => c.Report, state.Report));
        var line = canvas.Find(".el-content svg line");
        Assert.Equal("50%", line.GetAttribute(start));
        Assert.Equal("50%", line.GetAttribute(end));
        Assert.NotNull(line.GetAttribute("stroke-dasharray"));
        Assert.Equal(bounds, item.ToElement().Bounds);
    }

    [Fact]
    public void Edit_StrokeProperties_UpdatesOnlyTheSelectedPartAndExposesExpressions()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var item = ElementViewModel.FromElement(new LineElement { Pen = Stroke });
        string? path = null;
        var grid = Render<PropertyGrid>(p => p.Add(c => c.Element, item)
            .Add(c => c.OnOpenExpressionEditor, value => path = value));

        grid.Find("[data-expand=Pen]").Click();
        grid.Find("[data-property='Pen.Style'] select").Change("DashDot");
        grid.Find("[data-property='Pen.Color'] .ink-value").Change("#AA123456");
        grid.Find("[data-property='Pen.Thickness'] .property-fx").Click();

        var result = Assert.IsType<LineElement>(item.ToElement());
        Assert.Equal(BorderLineStyle.DashDot, result.Pen.Style);
        Assert.Equal(Stroke.Thickness, result.Pen.Thickness);
        Assert.Equal(new Color(18, 52, 86, 170), result.Pen.Color);
        Assert.Equal("Pen.Thickness", path);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reopen_CustomStroke_PreservesCloneAndEvaluatesBoundsBeforeDrawing(bool json)
    {
        var source = new LineElement
        {
            Bounds = new(2.Mm(), 3.Mm(), 30.Mm(), 10.Mm()),
            Direction = LineDirection.BottomLeftToTopRight,
            Pen = Stroke
        };
        var report = ReportBuilder.Create("Stroke").Detail(b => b.Height(25)
            .Element(source).Bind("Bounds.Width", "42")).Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var item = Assert.Single(state.Report.FindBand(DesignerBandKind.Detail)!.Elements);
        var copy = item.Clone();
        Assert.Equal(Stroke, Assert.IsType<LineElement>(copy.ToElement()).Pen);
        copy.LineDir = LineDirection.Vertical;
        Assert.Equal(source.Direction, item.LineDir);
        var reopened = new DesignerState();
        if (json) reopened.LoadRepJson(state.SaveRepJson());
        else reopened.Load(state.Save());
        var definition = reopened.BuildDefinition();
        var saved = Assert.IsType<LineElement>(Assert.Single(definition.Detail.Elements));
        Assert.Equal(Stroke, saved.Pen);
        Assert.Equal("42", saved.PropertyExpressions["Bounds.Width"]);
        var pages = await new Report(definition, report.DataSources).PaginateAsync();
        var line = Assert.Single(Assert.Single(pages.Pages).Primitives.OfType<DrawLinePrimitive>());
        Assert.Equal(42.Mm(), line.To.X - line.From.X);
        Assert.Equal(Stroke.Color, line.Pen.Color);
        Assert.Equal(Stroke.Thickness, line.Pen.Thickness);
        Assert.Equal(Stroke.Style, line.Pen.Style);
        using var output = new MemoryStream();
        new SkiaPdfExporter().Export(pages, output);
        using var pdf = PdfDocument.Open(output.ToArray());
        Assert.Equal(1, pdf.NumberOfPages);
    }
}
