using Microsoft.Extensions.DependencyInjection;

namespace Reporting.Output.Pdf.Protection;

public static class PdfProtectionRegistration
{
    public static IServiceCollection AddPdfProtection<TPolicy>(this IServiceCollection services,
        PdfProtectionOptions? options = null) where TPolicy : class, IPdfProtectionPolicy
    {
        ArgumentNullException.ThrowIfNull(services);
        options?.Validate();
        services.AddSingleton(_ => new PdfProtectionProvider(options));
        services.AddScoped<IPdfProtectionPolicy, TPolicy>();
        services.AddScoped(provider =>
        {
            var renderer = provider.GetService<SkiaPdfExporter>()
                ?? new SkiaPdfExporter(provider.GetService<PdfExportOptions>());
            return renderer.WithProtection(provider.GetRequiredService<PdfProtectionProvider>(),
                provider.GetRequiredService<IPdfProtectionPolicy>());
        });
        services.AddScoped<IPdfDownloadPolicy>(provider => provider.GetRequiredService<ProtectedPdfExporter>());
        return services;
    }
}
