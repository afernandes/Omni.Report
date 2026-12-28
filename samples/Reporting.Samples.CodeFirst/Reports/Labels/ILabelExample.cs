using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Rendering;

namespace Reporting.Samples.CodeFirst.Reports;

public interface ILabelExample
{
    static IReadOnlyList<ILabelExample> All { get; } = [.. Gs1LabelExample.All, new Sample40_Shipping()];

    string Number { get; }
    string Slug { get; }
    string Title { get; }
    Report Build(int count = 3);
    RenderedReport Record(ITextMeasurer metrics, int count = 3);
}
