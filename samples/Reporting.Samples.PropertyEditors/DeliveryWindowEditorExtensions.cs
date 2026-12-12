using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Features.Creation;
using Reporting.Designer.Blazor.Features.Diagnostics;
using Reporting.Designer.Blazor.Features.Formatting;
using Microsoft.Extensions.DependencyInjection;
using Omni.Blazor;
using Reporting.Designer.Blazor.PropertyEditing;

namespace Reporting.Samples.PropertyEditors;

public static class DeliveryWindowEditorExtensions
{
    public static IServiceCollection AddDeliveryWindowEditors(this IServiceCollection services)
    {
        services.AddOmniComponents();
        services.AddSingleton<IDesignerAction, ExpiryBadgeAction>();
        services.AddSingleton<IDesignerToolbarProvider, ExpiryBadgeAction>();
        services.AddSingleton<IReportResourceProvider, BrandResources>();
        services.AddSingleton<IDesignerPanel, SelectionPanel>();
        services.AddSingleton<IReportTemplateProvider, OrderTemplateProvider>();
        return services.AddOmniReportPropertyEditors(editors => editors
            .Register<BusinessCalendarEditor>("business-calendar")
            .ForProperty<DeliveryWindow, DateOnly?>(window => window.ExpiresOn, "business-calendar"));
    }
}
