namespace Reporting.DataSources;

/// <summary>Isolates one preview from the live registry and counts rows before filtering and grouping.</summary>
public sealed class PreviewDataSession
{
    private readonly Dictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Use a positive bound per source for sampling or null for an explicit full run.</summary>
    public PreviewDataSession(int? rowsPerSource = 100)
    {
        if (rowsPerSource is <= 0) throw new ArgumentOutOfRangeException(nameof(rowsPerSource));
        RowsPerSource = rowsPerSource;
    }

    /// <summary>Maximum rows consumed per source. No extra record is read to detect truncation.</summary>
    public int? RowsPerSource { get; }

    /// <summary>Rows consumed by source, available after preparation.</summary>
    public IReadOnlyDictionary<string, int> Counts => _counts;

    /// <summary>True when at least one source reached the sample boundary.</summary>
    public bool ReachedLimit => RowsPerSource is int limit && _counts.Values.Any(count => count >= limit);

    /// <summary>Wraps sources without changing their schema or the registry used for final execution.</summary>
    public DataSourceRegistry Wrap(DataSourceRegistry registry)
    {
        var preview = new DataSourceRegistry();
        foreach (var name in registry.Names)
            preview.Register(new PreviewDataSource(registry.Get(name), RowsPerSource, count => _counts[name] = count));
        return preview;
    }
}
