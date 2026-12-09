using Reporting.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Reporting.Viewer.Blazor;

/// <summary>DI helpers for hosts that embed the <see cref="ReportViewer"/>.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers the default <see cref="ReportViewerOptions"/> in the container.
    /// Hosts may override with <c>services.Configure&lt;ReportViewerOptions&gt;(...)</c>.</summary>
    public static IServiceCollection AddOmniReportViewer(
        this IServiceCollection services,
        Action<ReportViewerOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOmniReportLocalization();
        services.AddLocalization();
        services.AddOptions<ReportViewerOptions>();
        if (configure is not null)
        {
            services.Configure(configure);
        }
        services.TryAddSingleton(sp => sp.GetRequiredService<IOptions<ReportViewerOptions>>().Value);
        return services;
    }
}
