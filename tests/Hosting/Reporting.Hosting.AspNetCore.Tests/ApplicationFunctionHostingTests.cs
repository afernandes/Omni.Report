using Microsoft.Extensions.DependencyInjection;
using Reporting.Bands;
using Reporting.DataSources;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Expressions;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.Hosting.AspNetCore.Tests;

public sealed class ApplicationFunctionHostingTests
{
    [Fact]
    public async Task UseFunctions_RegisteredDelegate_IsDiscoveredAndUsedByHostedPaginator()
    {
        var services = new ServiceCollection();
        services.AddReporting(builder => builder.UseFunctions(f => f.Register("Tax", (decimal amount) => amount * 0.2m)));
        using var provider = services.BuildServiceProvider();
        Assert.Equal("Tax", Assert.Single(provider.GetRequiredService<ExpressionFunctionRegistry>().Functions).Name);
        var box = new TextBoxElement
        {
            Expression = "{Code.Tax(50):N2}",
            Bounds = new(Unit.Zero, Unit.Zero, Unit.FromMm(50), Unit.FromMm(6))
        };
        var definition = new ReportDefinition("Tax", PageSetup.A4Portrait, new DetailBand(Unit.FromMm(8), new([box])));
        var rendered = await provider.GetRequiredService<IReportPaginator>().PaginateAsync(new PaginationRequest
        {
            Definition = definition, DataSources = new DataSourceRegistry(), CodeFunctionResolver = (_, _) => -1
        });
        Assert.Contains(rendered.Pages[0].Primitives.OfType<DrawTextPrimitive>(), text => text.Text == "10,00");
    }
}
