using System.Linq.Expressions;
using System.Reflection;
using Reporting.Designer.Blazor.Services;
using Reporting.Metadata;
using Reporting.Elements;
using Reporting.Designer.Blazor.PropertyEditing.Sections;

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
        var key = (typeof(TOwner), PathOf(property));
        _options.Remove(key);
        _properties[key] = id;
        return this;
    }

    private static string PathOf<TOwner, TValue>(Expression<Func<TOwner, TValue>> property)
    {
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

        return path;
    }

    private readonly Dictionary<(Type Owner, string Path), Func<PropertyOptionContext, PropertyOptions>> _options = new();
    private readonly List<(Type Owner, Type Component)> _sections = [];

    private static readonly Dictionary<(Type Owner, string Path), Func<PropertyOptionContext, PropertyOptions>> DefaultOptions = new()
    {
        [(typeof(TablixElement), nameof(TablixElement.DataSetName))] = context => new(
            context.DataSources.Select(source => new PropertyOption<object?>(source.Name, source.Name)).ToArray(), true),
        [(typeof(ImageElement), nameof(ImageElement.Expression))] = FieldOptions,
        [(typeof(TextBoxElement), nameof(TextBoxElement.Expression))] = FieldOptions,
        [(typeof(BarcodeElement), nameof(BarcodeElement.Expression))] = FieldOptions
    };

    public PropertyEditorRegistry()
    {
        ForProperty<Reporting.Components.RotatableReportComponentElement, double>(item => item.Angle, "text-angle");
        ForProperty<RotatableElement, double>(text => text.Angle, "text-angle");
        Section<ImageElement, ImagePropertySection>();
        Section<BarcodeElement, BarcodePropertySection>();
        Section<TablixElement, TablixPropertySection>();
    }

    private static PropertyOptions FieldOptions(PropertyOptionContext context) => new(
        context.Fields.Select(field => new PropertyOption<object?>($"Fields.{field}", field)).ToArray(), true);

    /// <summary>Registers an additional editing section for an element family.</summary>
    public PropertyEditorRegistry Section<TOwner, TSection>()
        where TOwner : ReportElement where TSection : PropertySectionComponent
    {
        var entry = (typeof(TOwner), typeof(TSection));
        if (!_sections.Contains(entry)) _sections.Add(entry);
        return this;
    }

    internal IEnumerable<Type> SectionsFor(Type owner) =>
        _sections.Where(entry => entry.Owner.IsAssignableFrom(owner)).Select(entry => entry.Component).Distinct();

    /// <summary>Supplies typed choices on each render. String properties may also accept free text.</summary>
    public PropertyEditorRegistry OptionsFor<TOwner, TValue>(Expression<Func<TOwner, TValue>> property,
        Func<PropertyOptionContext, IEnumerable<PropertyOption<TValue>>> provider, bool allowCustomText = false)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(provider);
        if (allowCustomText && typeof(TValue) != typeof(string))
            throw new ArgumentException("Free text requires a string property.", nameof(allowCustomText));

        var key = (typeof(TOwner), PathOf(property));
        _properties.Remove(key);
        _options[key] = context => new PropertyOptions(
            provider(context).Select(item => new PropertyOption<object?>(item.Value, item.Label)).ToArray(), allowCustomText);
        return this;
    }

    internal PropertyOptions? OptionsFor(PropertyOptionContext context, string path, bool editorOverride)
    {
        for (Type? current = context.Model.GetType(); current is not null; current = current.BaseType)
        {
            if (_properties.TryGetValue((current, path), out var editor))
            {
                if (editor == "text-angle" && !_editors.ContainsKey(editor) &&
                    context.Model is IRotationTarget { SupportsFreeRotation: false })
                {
                    return new PropertyOptions(
                        [new(0d, "→ 0°"), new(90d, "↓ 90°"), new(180d, "← 180°"), new(270d, "↑ 270°")], false);
                }
                return null;
            }
            if (_options.TryGetValue((current, path), out var provider)) return provider(context);
        }
        if (editorOverride) return null;
        // A single field picker cannot represent a structured text document.
        if (path == nameof(TextBoxElement.Expression) &&
            context.Model is TextBoxElement { Paragraphs.Count: > 0 } or TextBoxElement { TextRuns.Count: > 0 })
        {
            return null;
        }
        for (Type? current = context.Model.GetType(); current is not null; current = current.BaseType)
        {
            if (DefaultOptions.TryGetValue((current, path), out var provider)) return provider(context);
        }
        return null;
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
