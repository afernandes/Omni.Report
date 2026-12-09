using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Omni.Localization;
using Reporting.Localization;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Components;

/// <summary>Resolves component chrome in the current circuit and retains English for standalone components.</summary>
public abstract class LocalizedDesignerComponent : ComponentBase
{
    [Inject] private IServiceProvider LocalizationServices { get; set; } = default!;
    private Func<string, object?[], string>? _translate;

    protected string GetBandLabel(BandViewModel band) =>
        band.Kind == DesignerBandKind.SubDetail && !string.IsNullOrEmpty(band.DataMember)
            ? T("Sub-detail · {0}", band.DataMember)
            : T(band.DisplayLabel);

    protected string T(string key, params object?[] arguments) => (_translate ??= ResolveTranslator())(key, arguments);

    private Func<string, object?[], string> ResolveTranslator()
    {
        if (LocalizationServices.GetService<OmniLocalizationResource<ReportResource>>() is not null)
        {
            var localizer = LocalizationServices.GetRequiredService<IOmniLocalizer<ReportResource>>();
            return (key, arguments) => localizer.Format(key, arguments: arguments);
        }

        return static (key, arguments) =>
            arguments.Length == 0 ? key : string.Format(CultureInfo.CurrentCulture, key, arguments);
    }
}
