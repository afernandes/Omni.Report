using Reporting.Layout;
using Reporting.Parameters;

namespace Reporting.Viewer.Blazor;

/// <summary>Host-provided execution and parameter metadata for an interactive report.</summary>
public sealed class ReportViewerSource
{
    /// <summary>Parameters to edit, in report order.</summary>
    public required IReadOnlyList<ReportParameter> Parameters { get; init; }

    /// <summary>Host-supplied starting values, including hidden parameters.</summary>
    public IReadOnlyDictionary<string, object?> InitialValues { get; init; } = new Dictionary<string, object?>();

    /// <summary>Prepares a new document for the supplied values. Ownership of the result transfers to the viewer.</summary>
    public required Func<IReadOnlyDictionary<string, object?>, CancellationToken, Task<PreparedReport>> PrepareAsync { get; init; }

    /// <summary>Resolves the complete option list for a query-backed parameter against the current draft values.</summary>
    public Func<ParameterAvailableValues, IReadOnlyDictionary<string, object?>, CancellationToken,
        Task<IReadOnlyList<ParameterValue>>>? ResolveValuesAsync { get; init; }
}
