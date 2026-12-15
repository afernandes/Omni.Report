namespace Reporting.Maps;

/// <summary>
/// Process-wide registry of named GeoJSON shape sets used as a Map element's vector basemap.
/// The optional <c>Reporting.Maps</c> package registers bundled sets (e.g. <c>"brazil"</c>) via
/// <c>MapShapes.RegisterBuiltIns()</c>; hosts may register their own higher-resolution GeoJSON.
/// The layout engine resolves <see cref="Elements.MapElement.ShapeSet"/> against this registry.
/// Registration is idempotent and thread-safe.
/// </summary>
public static class MapShapeRegistry
{
    private static MapShapeCatalog _catalog = MapShapeCatalog.Empty;

    /// <summary>Captures all registrations without observing subsequent changes.</summary>
    public static MapShapeCatalog Snapshot() => Volatile.Read(ref _catalog);

    /// <summary>Registers or replaces a process-wide shape set for future executions.</summary>
    public static void Register(string name, string geoJson)
    {
        MapShapeCatalog current;
        do
        {
            current = Snapshot();
        }
        while (Interlocked.CompareExchange(ref _catalog, current.With(name, geoJson), current) != current);
    }

    /// <summary>Resolves a process-wide shape set.</summary>
    public static string? Resolve(string? name) => Snapshot().Resolve(name);

    /// <summary>Checks whether a shape set exists.</summary>
    public static bool Contains(string? name) => Resolve(name) is not null;

    /// <summary>Names available for discovery.</summary>
    public static IReadOnlyCollection<string> Names => Snapshot().Names;
}
