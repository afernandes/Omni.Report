using System.Collections.Immutable;

namespace Reporting.Maps;

/// <summary>Immutable, case-insensitive GeoJSON catalog scoped to a host or report run.</summary>
public sealed class MapShapeCatalog
{
    private readonly ImmutableDictionary<string, string> _sets;

    private MapShapeCatalog(ImmutableDictionary<string, string> sets) => _sets = sets;

    /// <summary>An isolated catalog with no fallback to process registrations.</summary>
    public static MapShapeCatalog Empty { get; } = new(
        ImmutableDictionary.Create<string, string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>Returns a new catalog with the specified set registered or replaced.</summary>
    public MapShapeCatalog With(string name, string geoJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(geoJson);
        return new(_sets.SetItem(name, geoJson));
    }

    /// <summary>Looks up a named shape set in this catalog only.</summary>
    public string? Resolve(string? name)
        => string.IsNullOrWhiteSpace(name) ? null : _sets.GetValueOrDefault(name);

    /// <summary>Names available in this catalog.</summary>
    public IReadOnlyCollection<string> Names => _sets.Keys.ToArray();
}
