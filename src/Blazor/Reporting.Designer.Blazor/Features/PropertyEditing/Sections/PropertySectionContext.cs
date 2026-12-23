using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.PropertyEditing.Sections;

/// <summary>The selected element, its data schema and the Designer callbacks available to a registered section.</summary>
public sealed record PropertySectionContext(
    ElementViewModel Element,
    ReportElement Model,
    PropertyOptionContext Options,
    string? MasterDataSet,
    IEnumerable<DesignerRelation> Relations,
    EventCallback<string?> OnEditExpression,
    EventCallback<int> OnEditMeasure)
{
    public Func<int, CancellationToken, Task<Layout.ExpressionTestResult>>? TestBarcode { get; init; }
}
