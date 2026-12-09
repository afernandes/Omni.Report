using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Omni.Localization;

namespace Reporting.Localization;

/// <summary>Registers the shared reporting UI catalogs independently of any rendering or export backend.</summary>
public static class ReportLocalizationExtensions
{
    /// <summary>Adds English reference strings and Brazilian Portuguese translations once per container.</summary>
    public static IServiceCollection AddOmniReportLocalization(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(OmniLocalizationResource<ReportResource>)))
        {
            return services;
        }

        services.AddOmniLocalizationResource<ReportResource>("en", "en", ReadCatalog("en"));
        services.AddOmniTranslations<ReportResource>("pt-BR", ReadCatalog("pt-BR"), priority: -1000);
        return services;
    }

    private static Dictionary<string, string> ReadCatalog(string culture)
    {
        string name = $"Reporting.Localization.Catalogs.{culture}.json";
        using var stream = typeof(ReportResource).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing UI translation catalog '{name}'.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject().ToDictionary(
            entry => entry.Name, entry => entry.Value.GetString()!, StringComparer.Ordinal);
    }
}
