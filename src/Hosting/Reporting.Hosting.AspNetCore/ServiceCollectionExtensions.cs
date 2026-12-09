using Microsoft.Extensions.DependencyInjection;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Serialization;

namespace Reporting.Hosting;

/// <summary>DI entry point. Usage:
/// <code>
/// services.AddReporting(opts =&gt; opts
///     .UseSkiaRendering()
///     .UsePdfOutput()
///     .UseExcelOutput()
///     .UsePrinter&lt;WindowsSpoolerPrinter&gt;()
///     .AddDataSource("Sales", sales));
/// </code></summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddReporting(
        this IServiceCollection services,
        Action<ReportingBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var builder = new ReportingBuilder(services);
        // Exporters are selected explicitly by the host.
        builder.UseSkiaRendering();
        configure?.Invoke(builder);
        return services;
    }
}
