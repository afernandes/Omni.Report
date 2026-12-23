using Microsoft.Extensions.DependencyInjection;
using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Xunit;

namespace Reporting.Hosting.Tests;

public sealed class DigitalLinkHostingTests
{
    [Fact]
    public async Task PaginateAsync_HostConfiguration_IsolatesResolverAndRejectsMissingBase()
    {
        var code = new BarcodeElement
        {
            Symbology = BarcodeSymbology.QrCode,
            Bounds = new Rectangle(0.Mm(), 0.Mm(), 40.Mm(), 40.Mm()),
            Gs1 = new Gs1Definition { Format = Gs1Format.DigitalLink },
            Expression = "(01)09520123456788"
        };
        var request = new PaginationRequest
        {
            Definition = new ReportDefinition("Labels", PageSetup.A4Portrait,
                new DetailBand(50.Mm(), EquatableArray.Create<ReportElement>(code))),
            DataSources = new DataSourceRegistry()
        };
        using var configured = new ServiceCollection().AddReporting(options =>
            options.UseDigitalLink("https://example.org")).BuildServiceProvider();
        using var other = new ServiceCollection().AddReporting().BuildServiceProvider();
        var rendered = await configured.GetRequiredService<IReportPaginator>().PaginateAsync(request);
        Assert.Empty(rendered.Diagnostics);
        Assert.NotEmpty(rendered.Pages[0].Primitives.OfType<DrawRectanglePrimitive>());
        var rejected = await other.GetRequiredService<IReportPaginator>().PaginateAsync(request);
        Assert.Contains(rejected.Diagnostics, diagnostic => diagnostic.Code == "GS112");
        Assert.Empty(rejected.Pages[0].Primitives.OfType<DrawRectanglePrimitive>());
    }
}
