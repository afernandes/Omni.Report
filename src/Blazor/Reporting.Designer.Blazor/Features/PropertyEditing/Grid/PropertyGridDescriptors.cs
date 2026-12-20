using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Services;

/// <summary>
/// Discovers the <see cref="PropertyGridAttribute"/>-annotated properties of a
/// <see cref="ReportElement"/> type via reflection — which naturally includes properties
/// <b>inherited</b> from base records — picks an editor by the property's <b>type</b>, and builds an
/// immutable setter equivalent to <c>element with { Prop = value }</c>. Results are cached per type.
/// </summary>
/// <remarks>
/// This reads metadata only. It never participates in code-first / low-level authoring, rendering, or
/// serialization — those keep working untouched whether or not an element is annotated.
/// </remarks>
public static class PropertyGridDescriptors
{
    private static PropertyGridAttribute? GetEditorMetadata(PropertyInfo property) =>
        property.DeclaringType == typeof(Font) && property.Name is nameof(Font.Family) or nameof(Font.Size) or nameof(Font.Style)
            ? new PropertyGridAttribute { Editor = "font" }
            : property.GetCustomAttribute<PropertyGridAttribute>();

    private static readonly ConcurrentDictionary<Type, IReadOnlyList<PropertyGridDescriptor>> Cache = new();

    /// <summary>Returns the editable descriptors for an element type (base + derived properties),
    /// grouped-ready (ordered by <c>Order</c> then label). Cached.</summary>
    public static IReadOnlyList<PropertyGridDescriptor> For(Type elementType)
        => Cache.GetOrAdd(elementType, Build);

    private static readonly ConcurrentDictionary<(Type Owner, string Path), PropertyGridDescriptor> DirectPaths = new();

    /// <summary>Creates the same descriptor for an existing property with a specialized literal editor.</summary>
    public static PropertyGridDescriptor ForPath(Type owner, string path) =>
        DirectPaths.GetOrAdd((owner, path), static key =>
        {
            var existing = For(key.Owner).FirstOrDefault(property => property.Path == key.Path);
            if (existing is not null) return existing;
            var metadata = ReportPropertyPath.Find(key.Owner, key.Path)
                ?? throw new ArgumentException($"Unknown editable property {key.Owner.Name}.{key.Path}.");
            var chain = new List<PropertyInfo>();
            var type = key.Owner;
            foreach (var name in key.Path.Split('.'))
            {
                var member = type.GetProperty(name)!;
                chain.Add(member);
                type = Nullable.GetUnderlyingType(member.PropertyType) ?? member.PropertyType;
            }
            var attribute = GetEditorMetadata(chain[^1]);
            return new PropertyGridDescriptor(key.Path, attribute?.Label ?? chain[^1].Name, attribute?.Placeholder,
                metadata.ValueType, attribute?.Editor ?? InferEditor(metadata.ValueType), attribute?.Category ?? "General",
                attribute?.Order ?? 0, BuildGetter(chain), BuildSetter(chain), true, key.Path, metadata.HasDefault, metadata.DefaultValue)
            {
                ExplicitEditor = attribute?.Editor is not null,
                IsNullable = AcceptsNull(chain[^1]),
            };
        });

    private static IReadOnlyList<PropertyGridDescriptor> Build(Type type)
    {
        var list = new List<PropertyGridDescriptor>();
        Collect(type, chain: [], prefix: null, list);
        if (typeof(ReportElement).IsAssignableFrom(type) && type.GetProperty(nameof(ReportElement.Style)) is { } style)
        {
            var appearance = new List<PropertyGridDescriptor>();
            Collect(style.PropertyType, [style], style.Name, appearance);
            bool textStyle = type.GetCustomAttribute<TextStyledAttribute>(inherit: true) is not null;
            list.AddRange(appearance.Where(d => textStyle || d.Name is "Style.BackgroundColor" or "Style.BackgroundGradientEndColor" or "Style.BackgroundGradient"));
        }
        for (int i = 0; i < list.Count; i++)
        {
            var metadata = ReportPropertyPath.Find(type, list[i].Path);
            list[i] = list[i] with
            {
                Bindable = metadata is not null,
                HasDefault = list[i].HasDefault || metadata?.HasDefault == true,
                DefaultValue = list[i].HasDefault ? list[i].DefaultValue : metadata?.DefaultValue,
            };
        }
        return list.OrderBy(d => d.Order).ThenBy(d => d.Label, StringComparer.Ordinal).ToList();
    }

    /// <summary>Recursively collects descriptors. <c>GetProperties</c> on a concrete type already returns
    /// BASE + DERIVED properties — that's what makes inheritance automatic. A <c>[PropertyGrid(Nested)]</c>
    /// property (e.g. the shared <c>Style</c>) is FLATTENED: its own annotated properties become rows with
    /// a dotted path (<c>"Style.ForeColor"</c>), so a single grid edits the nested record immutably.</summary>
    private static void Collect(Type ownerType, IReadOnlyList<PropertyInfo> chain, string? prefix, List<PropertyGridDescriptor> list)
    {
        foreach (var prop in ownerType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.SetMethod?.IsPublic != true || prop.GetIndexParameters().Length != 0
                || prop.GetCustomAttribute<BrowsableAttribute>()?.Browsable == false)
            {
                continue;
            }

            var attr = GetEditorMetadata(prop);
            if (attr is null && prop.DeclaringType?.Assembly != typeof(ReportElement).Assembly
                && typeof(ReportElement).IsAssignableFrom(prop.DeclaringType))
            {
                attr = new PropertyGridAttribute();
            }
            if (attr is null)
            {
                continue;
            }
            var path = prefix is null ? prop.Name : $"{prefix}.{prop.Name}";
            var nextChain = new List<PropertyInfo>(chain) { prop };
            if (attr.Nested)
            {
                Collect(prop.PropertyType, nextChain, path, list); // flatten the nested record's [PropertyGrid] props
                continue;
            }
            var editor = attr.Editor ?? InferEditor(prop.PropertyType);
            var declaredDefault = prop.GetCustomAttribute<DefaultValueAttribute>();
            list.Add(new PropertyGridDescriptor(
                Name: path,
                Label: attr.Label ?? prop.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? prop.Name,
                Placeholder: attr.Placeholder,
                Type: prop.PropertyType,
                Editor: editor,
                Category: attr.Category ?? prop.GetCustomAttribute<CategoryAttribute>()?.Category ?? "General",
                Order: attr.Order,
                Get: BuildGetter(nextChain),
                Set: BuildSetter(nextChain),
                PropertyPath: path,
                HasDefault: declaredDefault is not null,
                DefaultValue: declaredDefault?.Value)
            {
                ExplicitEditor = attr.Editor is not null,
                IsNullable = AcceptsNull(prop),
                Description = prop.GetCustomAttribute<DescriptionAttribute>()?.Description,
            });
        }
    }

    private static bool AcceptsNull(PropertyInfo property) =>
        Nullable.GetUnderlyingType(property.PropertyType) is not null ||
        (!property.PropertyType.IsValueType && new NullabilityInfoContext().Create(property).WriteState != NullabilityState.NotNull);

    /// <summary>Maps a property's CLR type to a default editor id. An explicit
    /// <c>[PropertyGrid(Editor=…)]</c> overrides this.</summary>
    public static string InferEditor(Type t)
    {
        var u = Nullable.GetUnderlyingType(t) ?? t;
        if (u == typeof(DateOnly) || u == typeof(TimeOnly) || u == typeof(DateTime) || u == typeof(DateTimeOffset)) return "temporal";
        if (u == typeof(Font) || u == typeof(FontStyle)) return "font";
        if (ReportCompoundAttribute.For(u) is not null) return "compound";
        if (u == typeof(bool)) return "toggle";
        if (u.IsEnum) return "enum";
        if (u == typeof(Color)) return "color-picker";
        if (u == typeof(Unit)) return "unit-spinner";
        if (u == typeof(int) || u == typeof(long) || u == typeof(short) || u == typeof(byte)
            || u == typeof(sbyte) || u == typeof(uint) || u == typeof(ulong) || u == typeof(ushort)
            || u == typeof(double) || u == typeof(decimal) || u == typeof(float))
        {
            return "number"; // every numeric scalar → number editor (so it's also bindable, not a raw text box)
        }
        if (u.IsGenericType && u.GetGenericTypeDefinition() == typeof(EquatableArray<>))
        {
            return "list";
        }
        if (u == typeof(EquatableDictionary<string, string>)) return "dict";
        return u == typeof(string) ? "text" : "unsupported";
    }

    /// <summary>Reads the value at the end of a property <paramref name="chain"/> (e.g.
    /// <c>element → Style → ForeColor</c>), returning null if any record on the way is null. Takes
    /// <c>object</c> so the same machinery serves list items (e.g. a <c>GaugeRange</c>), not only
    /// <see cref="ReportElement"/>.</summary>
    private static Func<object, object?> BuildGetter(IReadOnlyList<PropertyInfo> chain)
        => element =>
        {
            object? current = element;
            foreach (var prop in chain)
            {
                if (current is null && prop.DeclaringType is { } owner)
                {
                    current = ReportCompoundAttribute.CreateDefault(owner);
                }
                if (current is null)
                {
                    return null;
                }
                current = prop.GetValue(current);
            }
            return current;
        };

    /// <summary>Builds an immutable setter over a property <paramref name="chain"/> using each record's
    /// synthesized <c>&lt;Clone&gt;$</c>: it rebuilds the chain bottom-up (clone the leaf's owner, set the
    /// property; clone its owner, point it at the new child; …) so the original element — and every record
    /// on the path — is untouched. Equivalent to <c>element with { Style = element.Style with { ForeColor
    /// = value } }</c>, generically. (Setting an <c>init</c>-only property via reflection is allowed —
    /// <c>init</c> is a compile-time constraint — and here it targets a fresh copy, never the original.)</summary>
    private static Func<object, object?, object> BuildSetter(IReadOnlyList<PropertyInfo> chain)
        => (element, value) => SetChain(element, chain, 0, value)!;

    private static object? SetChain(object obj, IReadOnlyList<PropertyInfo> chain, int index, object? leaf)
    {
        var copy = obj.GetType().IsValueType
            ? System.Runtime.CompilerServices.RuntimeHelpers.GetObjectValue(obj)
            : CloneMethod(obj.GetType()).Invoke(obj, null)!;
        if (index == chain.Count - 1)
        {
            chain[index].SetValue(copy, leaf);
            return copy;
        }
        var child = chain[index].GetValue(obj) ?? ReportCompoundAttribute.CreateDefault(chain[index].PropertyType);
        if (child is null)
        {
            return obj; // can't navigate into a null nested record — leave the element unchanged
        }
        var updated = SetChain(child, chain, index + 1, leaf);
        if (obj is Style style && chain[index].Name is nameof(Style.Font) or nameof(Style.Border) && updated is not null)
        {
            return style.WithCompoundMember(chain[index].Name, chain[index + 1].Name, updated);
        }
        chain[index].SetValue(copy, updated);
        return copy;
    }

    private static readonly ConcurrentDictionary<Type, MethodInfo> CloneCache = new();

    private static MethodInfo CloneMethod(Type type) => CloneCache.GetOrAdd(type, t =>
        t.GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"{t} is not a record (no <Clone>$ method)."));
}
