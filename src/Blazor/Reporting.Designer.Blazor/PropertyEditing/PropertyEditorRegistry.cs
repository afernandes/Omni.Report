using System.Linq.Expressions;
using System.Reflection;
using Reporting.Designer.Blazor.Services;
using Reporting.Metadata;

namespace Reporting.Designer.Blazor.PropertyEditing;

/// <summary>Resolves literal editors for one host. Expression editing belongs to the property row.</summary>
public sealed class PropertyEditorRegistry
{
    private readonly Dictionary<string, Type> _editors = new(StringComparer.Ordinal);
    private readonly Dictionary<(Type Owner, string Path), string> _properties = new();
    private readonly Dictionary<Type, string> _types = new();

    internal static PropertyEditorRegistry Default { get; } = new();

    /// <summary>Registers a component under an ID usable from attributes and fluent overrides.</summary>
    public PropertyEditorRegistry Register<TEditor>(string id) where TEditor : PropertyEditorComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _editors[id] = typeof(TEditor);
        return this;
    }

    /// <summary>Overrides the default for a value type, including its nullable counterpart.</summary>
    public PropertyEditorRegistry ForType<TValue>(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _types[Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue)] = id;
        return this;
    }

    /// <summary>Overrides a single writable path. The most specific owner registration wins.</summary>
    public PropertyEditorRegistry ForProperty<TOwner, TValue>(Expression<Func<TOwner, TValue>> property, string id)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var names = new Stack<string>();
        var node = property.Body;
        while (node is MemberExpression { Member: PropertyInfo member, Expression: { } receiver })
        {
            names.Push(member.Name);
            node = receiver;
        }
        var path = string.Join('.', names);
        if (node != property.Parameters[0] || ReportPropertyPath.Find(typeof(TOwner), path) is null)
            throw new ArgumentException("Select a writable property path on the supplied owner.", nameof(property));

        _properties[(typeof(TOwner), path)] = id;
        return this;
    }

    internal (string Id, Type? Component, bool Override) Resolve(Type owner, PropertyGridDescriptor property)
    {
        string? id = null;
        for (Type? current = owner; current is not null; current = current.BaseType)
            if (_properties.TryGetValue((current, property.Path), out id)) break;

        if (id is null && property.ExplicitEditor) id = property.Editor;
        if (id is null) _types.TryGetValue(Nullable.GetUnderlyingType(property.Type) ?? property.Type, out id);
        var configured = id is not null;
        id ??= property.Editor;
        if (_editors.TryGetValue(id, out var component)) return (id, component, true);
        return (id, BuiltInPropertyEditors.Find(id), configured);
    }
}
