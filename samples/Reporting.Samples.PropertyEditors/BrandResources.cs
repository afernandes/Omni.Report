using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Styling;

namespace Reporting.Samples.PropertyEditors;

public sealed class BrandResources : IReportResourceProvider
{
    public IEnumerable<string> Fonts => ["Tahoma"];
    public IEnumerable<Color> Colors => [Color.FromRgb(25, 61, 85), Color.FromRgb(185, 75, 16)];
}
