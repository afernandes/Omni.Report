using Microsoft.Extensions.Localization;

namespace Reporting.Viewer.Blazor.Tests;

internal sealed class CustomViewerLocalizer : IStringLocalizer<ReportViewer>
{
    public LocalizedString this[string name] => name == "No report loaded."
        ? new(name, "Choose a delivery to preview.")
        : new(name, name, resourceNotFound: true);

    public LocalizedString this[string name, params object[] arguments] => this[name];

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        [this["No report loaded."]];
}
