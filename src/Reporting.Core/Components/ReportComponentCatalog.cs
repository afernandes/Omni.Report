using System.Collections.Immutable;

namespace Reporting.Components;

/// <summary>An immutable, host-specific allowlist shared by file readers and the Designer toolbox.</summary>
public sealed class ReportComponentCatalog
{
    private readonly ImmutableDictionary<string, ReportComponentRegistration> _components;

    private ReportComponentCatalog(ImmutableDictionary<string, ReportComponentRegistration> components) => _components = components;

    /// <summary>The built-in report vocabulary without external components.</summary>
    public static ReportComponentCatalog Empty { get; } = new(ImmutableDictionary<string, ReportComponentRegistration>.Empty);
    /// <summary>Registered components in stable ID order.</summary>
    public IEnumerable<ReportComponentRegistration> Components => _components.Values.OrderBy(item => item.Metadata.Id, StringComparer.Ordinal);

    /// <summary>Returns a catalog that includes the component. Duplicate IDs with different types are rejected.</summary>
    public ReportComponentCatalog With<T>() where T : ReportComponentElement, new()
    {
        var item = new ReportComponentRegistration(typeof(T), static () => new T());
        if (_components.TryGetValue(item.Metadata.Id, out var existing))
        {
            if (existing.ModelType == typeof(T)) return this;
            throw new InvalidOperationException($"Component ID '{item.Metadata.Id}' is already registered for '{existing.ModelType}'.");
        }
        return new(_components.Add(item.Metadata.Id, item));
    }

    /// <summary>Looks up a registration by its exact persistent ID.</summary>
    public ReportComponentRegistration? Find(string id) => _components.GetValueOrDefault(id);
}
