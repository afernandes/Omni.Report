using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Metadata;

namespace Reporting.Designer.Blazor.Features.Elements;

/// <summary>Keeps exact lookups separate from parent and child binding conflicts.</summary>
internal sealed class ElementBindings : Notifying
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> Values => _values;

    public string? Get(string path) => _values.GetValueOrDefault(path);

    public string? FindConflict(string path) => PropertyBindingPaths.FindConflict(_values.Keys, path);

    public bool IsBound(string path) => _values.ContainsKey(path) || FindConflict(path) is not null;

    public void SetExpression(string path, string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) _values.Remove(path);
        else _values[path] = expression;
        RaiseChanged();
    }

    public void Clear() => _values.Clear();

    // Hydration and cloning restore the snapshot without generating individual edit notifications.
    public void Restore(IEnumerable<KeyValuePair<string, string>> bindings)
    {
        foreach (var pair in bindings) _values[pair.Key] = pair.Value;
    }

    public EquatableDictionary<string, string> Snapshot() => _values.Count == 0
        ? EquatableDictionary<string, string>.Empty
        : new(_values);
}
