using Bunit;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Components;
using Reporting.Layout;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PreviewNavigatorTests : BunitContext
{
    [Fact]
    public async Task Navigate_PreparedPage_ShowsSourceWithoutRenderingThumbnails()
    {
        var report = ReportBuilder.Create("Sales")
            .Detail(b => b.Height(12).Label("Order summary").Id("order-title").At(0, 0).Size(45, 8))
            .Build();
        using var document = await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources
        });
        string? source = null;
        var navigator = Render<PreviewNavigator>(p => p
            .Add(c => c.Document, document)
            .Add(c => c.Source, id => source = id));

        Assert.Empty(navigator.FindAll("img"));
        var option = navigator.Find("select option[value='order-title']");
        Assert.Contains("Order summary", option.TextContent);
        navigator.Find("select").Change(option.GetAttribute("value"));
        Assert.Equal("order-title", source);
    }
}
