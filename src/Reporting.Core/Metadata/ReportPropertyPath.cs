using System.Collections.Concurrent;
using System.Reflection;
using Reporting.Bands;
using Reporting.Common;

namespace Reporting.Metadata;

/// <summary>A writable path and its effective type, default and evaluation phase on the concrete model.</summary>
public sealed class ReportPropertyPath
{
    private static readonly BoundedCache<(Type Owner, string Path), ReportPropertyPath?> Paths = new(2048);
    private static readonly ConcurrentDictionary<Type, object?> Defaults = new();

    private ReportPropertyPath(Type owner, string path, IReadOnlyList<PropertyInfo> members)
    {
        Owner = owner;
        Path = path;
        Members = members;
        ValueType = members[^1].PropertyType;
        Phase = owner == typeof(Paper.PageSetup) ? ReportEvaluationPhase.PageSetup
            : owner == typeof(Parameters.ReportParameter) ? ReportEvaluationPhase.Preparation
            : members.Any(member => member.IsDefined(typeof(DrawingPropertyAttribute))) ? ReportEvaluationPhase.Drawing
            : ReportEvaluationPhase.Layout;
        if (typeof(Elements.ReportElement).IsAssignableFrom(owner) && path == nameof(Elements.ReportElement.Id)) return;
        var value = Defaults.GetOrAdd(owner, CreateDefault);
        foreach (var member in members)
        {
            if (value is null && member.DeclaringType is { } parent) value = ReportCompoundAttribute.CreateDefault(parent);
            if (value is null) return;
            value = member.GetValue(value);
        }
        DefaultValue = value;
        HasDefault = true;
    }

    /// <summary>The concrete report model that owns the path.</summary>
    public Type Owner { get; }

    /// <summary>Case-sensitive path used in report files and by both authoring APIs.</summary>
    public string Path { get; }

    /// <summary>CLR result type expected from a binding.</summary>
    public Type ValueType { get; }

    /// <summary>The earliest phase requiring the resolved value.</summary>
    public ReportEvaluationPhase Phase { get; }

    /// <summary>True when the model supplies a reproducible literal for this path.</summary>
    public bool HasDefault { get; }

    /// <summary>The literal on a newly created owner, including null for inherited style values.</summary>
    public object? DefaultValue { get; }

    internal IReadOnlyList<PropertyInfo> Members { get; }

    /// <summary>Finds a path on the concrete owner. A missing or read-only path returns null.</summary>
    public static ReportPropertyPath? Find(Type owner, string path)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (string.IsNullOrWhiteSpace(path) || path.Length > 512) return null;
        return Paths.GetOrAdd((owner, path), static key => Build(key.Owner, key.Path));
    }

    private static ReportPropertyPath? Build(Type owner, string path)
    {
        var current = owner;
        var members = new List<PropertyInfo>();
        foreach (var name in path.Split('.'))
        {
            var member = current.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (name == nameof(Elements.ReportElement.PropertyExpressions) || member?.SetMethod?.IsPublic != true
                || member.GetIndexParameters().Length != 0)
            {
                return null;
            }
            members.Add(member);
            current = Nullable.GetUnderlyingType(member.PropertyType) ?? member.PropertyType;
        }
        return new ReportPropertyPath(owner, path, members.AsReadOnly());
    }

    private static object? CreateDefault(Type owner)
    {
        if (owner == typeof(DetailBand)) return DetailBand.Empty;
        if (owner == typeof(ReportBand)) return ReportBand.Empty(BandKind.ReportHeader);
        if (owner == typeof(SubDetailBand)) return SubDetailBand.Empty(string.Empty, string.Empty);
        if (owner == typeof(GroupBand)) return new GroupBand(string.Empty, string.Empty);
        return !owner.IsAbstract && (owner.IsValueType || owner.GetConstructor(Type.EmptyTypes) is not null)
            ? Activator.CreateInstance(owner) : null;
    }
}
