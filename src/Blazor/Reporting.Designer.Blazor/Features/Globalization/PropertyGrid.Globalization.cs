using Reporting.Elements;
using Reporting.Layout;

namespace Reporting.Designer.Blazor.Components;

public partial class PropertyGrid
{
    private static string? TranslationKey(ReportElement model) =>
        model.DiscoverMessages().FirstOrDefault()?.Key;
}
