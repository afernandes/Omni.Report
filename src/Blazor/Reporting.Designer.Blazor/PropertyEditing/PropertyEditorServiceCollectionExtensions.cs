using Microsoft.Extensions.DependencyInjection;

namespace Reporting.Designer.Blazor.PropertyEditing;

public static class PropertyEditorServiceCollectionExtensions
{
    /// <summary>Configures property editors for this application's Designer instances.</summary>
    public static IServiceCollection AddOmniReportPropertyEditors(this IServiceCollection services, Action<PropertyEditorRegistry> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        return services.Configure(configure);
    }
}
