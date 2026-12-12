using Microsoft.Extensions.DependencyInjection;

namespace Reporting.Designer.Blazor.ComponentEditing;

public static class ComponentEditorServiceCollectionExtensions
{
    public static IServiceCollection AddOmniReportComponentEditors(this IServiceCollection services,
        Action<ComponentEditorRegistry> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        return services.Configure(configure);
    }
}
