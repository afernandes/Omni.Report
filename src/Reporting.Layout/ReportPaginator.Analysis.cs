using Reporting.Data;
using Reporting.Layout.Pagination;
using Reporting.Layout.Tabular;

namespace Reporting.Layout;

public sealed partial class ReportPaginator
{
    /// <summary>Checks the analysis declaration and dependencies without opening a source or granting permission.</summary>
    public void ValidateAnalysis(ReportDefinition definition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var projection = definition.Analysis ?? throw new InvalidOperationException("No analysis projection was declared.");
        projection.Validate();
        AnalysisRules.Validate(definition, projection, _compiler, cancellationToken);
    }

    /// <summary>Defers authorization and reading until the exporter starts consuming rows.</summary>
    public AnalysisSource StreamAnalysis(PaginationRequest request, Func<ReportDefinition, AnalysisColumn, bool> authorize)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(authorize);
        return (sink, token) => CreateSession(request).ProjectAsync(request, authorize, token, sink);
    }

    /// <summary>Runs the authorized logical detail pipeline once without drawing pages.
    /// The host must check the definition, source binding and each complete expression.</summary>
    public Task<AnalysisTable> ProjectAsync(PaginationRequest request,
        Func<ReportDefinition, AnalysisColumn, bool> authorize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(authorize);
        return CreateSession(request).ProjectAsync(request, authorize, cancellationToken);
    }
}
