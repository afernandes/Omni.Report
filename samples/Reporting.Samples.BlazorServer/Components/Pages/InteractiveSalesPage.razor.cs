using Reporting.CodeFirst;
using Reporting.DataSources;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Viewer.Blazor;

namespace Reporting.Samples.BlazorServer.Components.Pages;

public partial class InteractiveSalesPage
{
    private ReportViewerSource _source = default!;

    protected override void OnInitialized()
    {
        var report = Sample25_InteractiveSales.BuildSummary();
        _source = new ReportViewerSource
        {
            Parameters = report.Definition.Parameters,
            ResolveValuesAsync = (domain, values, token) =>
                ParameterValueResolver.ResolveAsync(domain, report.DataSources, values, token),
            PrepareAsync = (values, token) => PrepareAsync(report, values, token)
        };
    }

    private static Task<PreparedReport> OpenDetailAsync(ReportDrillthrough target, CancellationToken token)
    {
        if (target.ReportName != Sample25_InteractiveSales.DetailName ||
            !new[] { "Region", "Store", "Product", "Period" }.All(key => target.Parameters.GetValueOrDefault(key) is string))
        {
            throw new InvalidOperationException("Unknown or incomplete sales detail target.");
        }
        return PrepareAsync(Sample25_InteractiveSales.BuildDetail(), target.Parameters, token);
    }

    private static Task<PreparedReport> PrepareAsync(Report report, IReadOnlyDictionary<string, object?> values,
        CancellationToken token) => new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            Parameters = values
        }, cancellationToken: token);
}
