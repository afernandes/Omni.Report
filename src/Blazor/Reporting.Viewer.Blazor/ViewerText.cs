using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Omni.Localization;
using Reporting.Localization;

namespace Reporting.Viewer.Blazor;

internal sealed class ViewerText(IServiceProvider services)
{
    private readonly IStringLocalizer<ReportViewer>? _legacy = services.GetService<IStringLocalizer<ReportViewer>>();
    private readonly IOmniLocalizer<ReportResource>? _localizer =
        services.GetService<OmniLocalizationResource<ReportResource>>() is null
            ? null
            : services.GetRequiredService<IOmniLocalizer<ReportResource>>();

    internal string Get(string key, params object[] arguments)
    {
        if (_legacy?[key, arguments] is { ResourceNotFound: false } translation)
        {
            return translation.Value;
        }

        return _localizer?.Format(key, arguments: arguments) ?? string.Format(CultureInfo.CurrentCulture, key, arguments);
    }
}
