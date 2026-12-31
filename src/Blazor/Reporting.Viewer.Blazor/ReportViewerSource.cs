using System.Collections.Frozen;
using Reporting.Layout;
using Reporting.Parameters;

namespace Reporting.Viewer.Blazor;

/// <summary>Host-provided execution and parameter metadata for an interactive report.</summary>
public sealed partial class ReportViewerSource
{
    private readonly FrozenDictionary<string, FixedReportParameter> _fixedValues = FrozenDictionary<string, FixedReportParameter>.Empty;
    private readonly FrozenDictionary<string, string> _parameterGroups = FrozenDictionary<string, string>.Empty;

    /// <summary>Parameters to edit, in report order.</summary>
    public required IReadOnlyList<ReportParameter> Parameters { get; init; }

    /// <summary>Host-supplied starting values, including hidden parameters.</summary>
    public IReadOnlyDictionary<string, object?> InitialValues { get; init; } = new Dictionary<string, object?>();

    /// <summary>Values imposed by the host for this execution, independent of editable defaults.</summary>
    public IReadOnlyDictionary<string, FixedReportParameter> FixedValues
    {
        get => _fixedValues;
        init => _fixedValues = value.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Optional group titles keyed by parameter name, in the report's field order.</summary>
    public IReadOnlyDictionary<string, string> ParameterGroups
    {
        get => _parameterGroups;
        init => _parameterGroups = value.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    internal bool IsEditable(ReportParameter parameter) => !parameter.Hidden && !FixedValues.ContainsKey(parameter.Name);

    internal Dictionary<string, object?> BindFixedValues(IReadOnlyDictionary<string, object?> values)
    {
        var result = new Dictionary<string, object?>(values, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, parameter) in FixedValues)
        {
            result[name] = parameter.Value;
        }
        return result;
    }

    internal Dictionary<string, object?> StartingValues()
    {
        var values = BindFixedValues(InitialValues);
        foreach (var p in Parameters.Where(p => p.DefaultValue is not null))
        {
            values.TryAdd(p.Name, p.DefaultValue);
        }
        return values;
    }

    /// <summary>Prepares a new document for the supplied values. Ownership of the result transfers to the viewer.</summary>
    public required Func<IReadOnlyDictionary<string, object?>, CancellationToken, Task<PreparedReport>> PrepareAsync { get; init; }

    /// <summary>Resolves the complete option list for a query-backed parameter against the current draft values.</summary>
    public Func<ParameterAvailableValues, IReadOnlyDictionary<string, object?>, CancellationToken,
        Task<IReadOnlyList<ParameterValue>>>? ResolveValuesAsync
    { get; init; }
}
