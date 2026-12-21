using Bunit;
using Reporting.CodeFirst;
using Reporting.Common;
using Reporting.Components;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Output.Pdf;
using Reporting.Samples.ExpiryBadge;
using Reporting.Serialization;
using Reporting.Styling;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ExpiryBadgeTests : BunitContext
{
    private static readonly ReportComponentCatalog Catalog = ReportComponentCatalog.Empty.With<ExpiryBadgeElement>();

    [Theory]
    [InlineData(".repx")]
    [InlineData(".repjson")]
    [InlineData(".omnireport")]
    [InlineData(".omnireport.json")]
    public async Task Rotate_ExternalComponent_RoundTripsThroughDesignerAndNativeVisual(string extension)
    {
        var report = ReportBuilder.Create("Tilt").Detail(b => b.Height(40)
            .ExpiryBadge(new DateOnly(2030, 6, 30)).Bounds(1, 2, 64, 30).Angle(15)).Build();
        var state = new DesignerState();
        state.LoadDefinition(report.Definition);
        var item = Assert.Single(state.Report.Bands.SelectMany(b => b.Elements));
        Assert.Equal(0, RotationSelection.Step([item]));
        Assert.True(RotationSelection.Apply([item], state.History, 23.5));
        var serializer = ReportFormats.ForFile(extension, Catalog);
        var copy = serializer.LoadFromBytes(serializer.SaveToBytes(state.BuildDefinition()));
        var badge = Assert.IsType<ExpiryBadgeElement>(Assert.Single(copy.Detail.Elements));
        Assert.Equal(23.5, badge.Angle);
        var result = await new Report(copy, report.DataSources).PaginateAsync();
        var native = Assert.Single(result.Pages[0].Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal(23.5, native.Style.Angle);
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        recorder.DrawPage(PageSetup.A4Portrait, page => page.ExpiryBadge(native.Bounds, badge.ExpiresOn, badge.Angle));
        var drawn = Assert.Single(recorder.ToRenderedReport().Pages[0].Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal(native.Text, drawn.Text);
        Assert.Equal(native.Bounds, drawn.Bounds);
        Assert.Equal(native.Style.Angle, drawn.Style.Angle);
        Assert.True(state.History.Undo());
        Assert.Equal(15, Assert.IsType<ExpiryBadgeElement>(item.ToElement()).Angle);
    }

    [Fact]
    public void Open_SalesContractExample_RequiresCatalogAndPreservesNestedComponent()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Sales.omnireport.json");
        Assert.Contains("sample.expiry-badge", Assert.Throws<FormatException>(() => ReportFormats.Open(path)).Message);
        var definition = ReportFormats.Open(path, Catalog);
        var matrix = Assert.IsType<TablixElement>(Assert.Single(definition.Detail.Elements));
        var badge = Assert.IsType<ExpiryBadgeElement>(matrix.Cells[0].Content);
        Assert.Equal(new DateOnly(2030, 6, 30), badge.ExpiresOn);
        var package = new OmniPackageSerializer(Catalog);
        Assert.Equal(definition, package.LoadFromBytes(package.SaveToBytes(definition)));
    }

    [Theory]
    [InlineData(".repx")]
    [InlineData(".repjson")]
    [InlineData(".omnireport")]
    [InlineData(".omnireport.json")]
    public void Load_RegisteredComponentInsideTablixCell_RestoresTypedBadge(string extension)
    {
        var report = ExpiryBadgeReport.Build().Definition;
        var badge = Assert.IsType<ExpiryBadgeElement>(Assert.Single(report.Detail.Elements));
        var table = new TablixElement
        {
            Bounds = badge.Bounds,
            Cells = EquatableArray.Create(new TablixCell(1, 0, badge))
        };
        var detail = report.Detail with { Elements = EquatableArray.Create<ReportElement>(table) };
        IReportSerializer serializer = ReportFormats.ForFile(extension, Catalog);

        using var stream = new MemoryStream();
        serializer.Save(report with { Detail = detail }, stream);
        stream.Position = 0;
        var reopened = serializer.Load(stream);
        var restored = Assert.IsType<TablixElement>(Assert.Single(reopened.Detail.Elements));
        Assert.Equal(badge, Assert.IsType<ExpiryBadgeElement>(Assert.Single(restored.Cells).Content));
    }

    [Fact]
    public void Insert_RegisteredToolboxComponent_CreatesIndependentEditableInstances()
    {
        ReportComponentElement? created = null;
        var toolbox = Render<ElementToolbox>(p => p.Add(x => x.Components, Catalog)
            .Add(x => x.OnAddComponent, registration => created = registration.Create()));
        var button = toolbox.Find("button[data-kind='sample.expiry-badge']");
        Assert.NotNull(button.QuerySelector("svg rect"));
        Assert.NotNull(button.QuerySelector("svg path[d='M7 3v4m10-4v4M3 10h18']"));
        button.Click();
        var first = Assert.IsType<ExpiryBadgeElement>(created);
        button.Click();
        Assert.NotEqual(first.Id, created!.Id);
        var vm = ElementViewModel.FromElement(first);
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, vm));
        grid.Find("[data-property=ExpiresOn] input").Change("2032-08-19");
        grid.Find("[data-property=DateFormat] select").Change("Long");
        grid.FindAll("[data-property=ShowCaption] button").Single(b => b.TextContent == "Off").Click();
        var clone = Assert.IsType<ExpiryBadgeElement>(vm.Clone().ToElement());
        Assert.NotEqual(first.Id, clone.Id);
        Assert.Equal(new DateOnly(2032, 8, 19), clone.ExpiresOn);
        Assert.Equal(BadgeDateFormat.Long, clone.DateFormat);
        Assert.False(clone.ShowCaption);
        Assert.Equal(first.Style.Border, clone.Style.Border);
    }

    [Fact]
    public async Task Paginate_BoundDateAndCaption_UsesEvaluatedValuesAndKeepsLiterals()
    {
        var literal = new DateOnly(2030, 6, 30);
        var report = ReportBuilder.Create("Expiry")
            .Parameters(p => p.Add<DateTime>("Due"))
            .Detail(detail => detail.Height(20).ExpiryBadge(literal)
                .Bind(nameof(ExpiryBadgeElement.ExpiresOn), "Parameters.Due")
                .Bind(nameof(ExpiryBadgeElement.ShowCaption), "false"))
            .Build();
        var pages = await report.PaginateAsync(new Dictionary<string, object?> { ["Due"] = new DateTime(2032, 8, 19) });
        var text = Assert.Single(Assert.Single(pages.Pages).Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal("2032-08-19", text.Text);
        var badge = Assert.IsType<ExpiryBadgeElement>(Assert.Single(report.Definition.Detail.Elements));
        Assert.Equal(literal, badge.ExpiresOn);
        Assert.True(badge.ShowCaption);
    }

    [Theory]
    [InlineData(".repx")]
    [InlineData(".repjson")]
    [InlineData(".omnireport")]
    [InlineData(".omnireport.json")]
    public async Task Reopen_CodeFirstDefinition_RetainsTypeAndDrawsSameTextAndBorderInPdf(string extension)
    {
        var report = ExpiryBadgeReport.Build();
        var original = Assert.IsType<ExpiryBadgeElement>(Assert.Single(report.Definition.Detail.Elements));
        var state = new DesignerState { Components = Catalog };
        state.LoadDefinition(report.Definition);
        var bytes = ReportFormats.ForFile(extension, Catalog).SaveToBytes(state.BuildDefinition());
        var reopened = new DesignerState { Components = Catalog };
        reopened.Load(bytes);
        Assert.EndsWith(extension, reopened.ActiveTab.FileName);
        var definition = reopened.BuildDefinition();
        var badge = Assert.IsType<ExpiryBadgeElement>(Assert.Single(definition.Detail.Elements));
        Assert.Equal(original, badge);
        var pages = await new Report(definition, report.DataSources).PaginateAsync();
        var page = Assert.Single(pages.Pages);
        var text = Assert.Single(page.Primitives.OfType<DrawTextPrimitive>());
        Assert.Equal("Expires: 2030-06-30", text.Text);
        Assert.Equal(badge.Id, text.SourceElementId);
        var expectedX = definition.PageSetup.Margins.Left + badge.Bounds.X;
        var expectedY = definition.PageSetup.Margins.Top + badge.Bounds.Y;
        var top = Assert.Single(page.Primitives.OfType<DrawLinePrimitive>(), line => line.Pen.Color == Color.FromHex("#B45309"));
        Assert.Equal(new Point(expectedX, expectedY), top.From);
        Assert.Equal(new Point(expectedX + badge.Bounds.Width, expectedY), top.To);

        using var output = new MemoryStream();
        new SkiaPdfExporter().Export(pages, output);
        using var pdf = PdfDocument.Open(output.ToArray());
        var pdfPage = Assert.Single(pdf.GetPages());
        Assert.Equal(text.Text, pdfPage.Text);
        var stroke = Assert.Single(pdfPage.Paths.Where(path => path.IsStroked && path.StrokeColor is not null), path =>
        {
            var (r, g, b) = path.StrokeColor!.ToRGBValues();
            return Math.Abs(r * 255 - 180) < 1 && Math.Abs(g * 255 - 83) < 1 && Math.Abs(b * 255 - 9) < 1;
        });
        var bounds = stroke.GetBoundingRectangle()!.Value;
        Assert.InRange(Math.Abs(bounds.Left - expectedX.ToPoints()), 0, 0.1);
        Assert.InRange(Math.Abs(bounds.Right - top.To.X.ToPoints()), 0, 0.1);
        Assert.InRange(Math.Abs(pdfPage.Height - bounds.Top - expectedY.ToPoints()), 0, 0.1);
    }

    [Theory]
    [InlineData(".repx")]
    [InlineData(".repjson")]
    [InlineData(".omnireport")]
    [InlineData(".omnireport.json")]
    public void Load_MissingComponentRegistration_IdentifiesComponentAndPreservesActiveDocument(string extension)
    {
        var report = ExpiryBadgeReport.Build();
        IReportSerializer writer = ReportFormats.ForFile(extension, Catalog);
        var bytes = writer.SaveToBytes(report.Definition);
        var otherHost = new DesignerState();
        var previous = otherHost.Report;
        var error = Assert.Throws<FormatException>(() =>
        {
            otherHost.Load(bytes);
        });
        Assert.Contains("sample.expiry-badge", error.Message);
        Assert.Same(previous, otherHost.Report);
    }
}
