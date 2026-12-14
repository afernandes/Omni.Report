using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Reporting.Designer.Blazor.Services;

public static partial class ServiceCollectionExtensions
{
    /// <summary>
    /// Configures where the expression and SQL editors load Monaco from. Not needed for the default: the Designer
    /// ships its own copy of Monaco and uses it when this is never called.
    /// </summary>
    /// <remarks>
    /// <para>Serving a different Monaco build from the host:</para>
    /// <code>
    /// builder.Services.AddOmniReportMonaco(o => o.BaseUrl = "/lib/monaco/vs");
    /// </code>
    /// </remarks>
    /// <exception cref="ArgumentException"><see cref="MonacoOptions.BaseUrl"/> was set to an empty string — leave it
    /// <see langword="null"/> to use the packaged copy.</exception>
    public static IServiceCollection AddOmniReportMonaco(this IServiceCollection services, Action<MonacoOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        var options = new MonacoOptions();
        configure(options);
        if (options.BaseUrl is { } baseUrl && string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new ArgumentException(
                "MonacoOptions.BaseUrl is empty. Set it to the Monaco min/vs URL or leave it null to use the " +
                "copy included with the designer.", nameof(configure));
        }
        services.RemoveAll<MonacoOptions>();
        services.AddSingleton(options);
        return services;
    }
}
