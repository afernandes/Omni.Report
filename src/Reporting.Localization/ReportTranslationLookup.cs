using System.Globalization;
using Omni.Localization;

namespace Reporting.Localization;

/// <summary>Adapts a typed Omni catalog to exact-culture report lookups without changing UI culture.</summary>
public static class ReportTranslationLookup
{
    /// <summary>Defers parent and default fallback to the document so local exact matches take priority.</summary>
    public static Func<string, CultureInfo, string?> From<TResource>(IOmniLocalizer<TResource> localizer)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        return (key, culture) =>
        {
            var result = localizer.Localize(key, culture);
            return !result.ResourceNotFound && result.ResolvedCulture?.Name == culture.Name ? result.Value : null;
        };
    }
}
