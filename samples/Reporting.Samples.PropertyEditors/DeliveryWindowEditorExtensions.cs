using Microsoft.Extensions.DependencyInjection;
using Omni.Blazor;
using Reporting.Designer.Blazor.PropertyEditing;

namespace Reporting.Samples.PropertyEditors;

public static class DeliveryWindowEditorExtensions
{
    public static IServiceCollection AddDeliveryWindowEditors(this IServiceCollection services)
    {
        services.AddOmniComponents();
        return services.AddOmniReportPropertyEditors(editors => editors
            .Register<BusinessCalendarEditor>("business-calendar")
            .ForProperty<DeliveryWindow, DateOnly?>(window => window.ExpiresOn, "business-calendar"));
    }
}
