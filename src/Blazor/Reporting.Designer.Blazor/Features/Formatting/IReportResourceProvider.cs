using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting;

/// <summary>Fonts and brand colors made available by the host application.</summary>
public interface IReportResourceProvider
{
    IEnumerable<string> Fonts { get; }
    IEnumerable<Color> Colors { get; }
}
