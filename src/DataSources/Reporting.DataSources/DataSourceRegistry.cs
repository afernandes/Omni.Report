using System.Collections.Concurrent;

namespace Reporting.DataSources;

/// <summary>
/// Name-keyed registry resolved at runtime by the layout engine to bind a
/// <c>DataSourceDefinition</c> to a concrete <see cref="IReportDataSource"/>.
/// </summary>
public sealed class DataSourceRegistry
{
    /// <summary>Optional host resources used to resolve declarative bindings.</summary>
    public SourceCatalog? Catalog { get; set; }

    /// <summary>True when execution is limited to a preview sample.</summary>
    public bool IsSample => Preview?.RowsPerSource is not null;

    internal PreviewDataSession? Preview { get; init; }

    /// <summary>Creates lazy bindings without changing shared registries. Explicit bindings
    /// always take precedence over a same-named unbound source, including on denial.</summary>
    public DataSourceRegistry Resolve(IEnumerable<Data.DataSourceDefinition> definitions,
        IReadOnlyDictionary<string, object?> parameters)
    {
        var bound = definitions.Where(d => d.Binding is not null).ToArray();
        if (bound.Length == 0) return this;
        var result = new DataSourceRegistry { Catalog = Catalog, Preview = Preview };
        foreach (var source in _sources.Values) result.Register(source);
        foreach (var definition in bound)
        {
            var limit = Preview?.RowsPerSource;
            if (limit.HasValue && Catalog is not null) limit = Math.Min(limit.Value, Catalog.SampleRows);
            var source = new BoundSource(definition, Catalog, parameters, limit);
            result.Register(Preview?.WrapSource(source, limit) ?? source);
        }
        return result;
    }

    private readonly ConcurrentDictionary<string, IReportDataSource> _sources = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers a source under its own name, replacing any previous one with that name.</summary>
    public void Register(IReportDataSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _sources[source.Name] = source;
    }

    /// <summary>Looks up a source without throwing when it is absent.</summary>
    public bool TryGet(string name, out IReportDataSource source)
        => _sources.TryGetValue(name, out source!);

    /// <summary>Looks up a source, throwing when it is absent. Use for the report's own declared sources,
    /// where a missing one is a definition error rather than a runtime condition.</summary>
    public IReportDataSource Get(string name)
        => _sources.TryGetValue(name, out var s)
            ? s
            : throw new InvalidOperationException($"No data source named '{name}' is registered.");

    /// <summary>Removes a source. False when it was not registered.</summary>
    public bool Remove(string name) => _sources.TryRemove(name, out _);

    /// <summary>Names of every registered source.</summary>
    public IEnumerable<string> Names => _sources.Keys;
}
