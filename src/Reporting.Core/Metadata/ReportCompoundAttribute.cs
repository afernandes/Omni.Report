using System.Collections.Concurrent;
using System.Reflection;

namespace Reporting.Metadata;

/// <summary>Declares the editable members of a compound and its public static default field, property or parameterless factory.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class ReportCompoundAttribute(string defaultMember, params string[] members) : Attribute
{
    private static readonly ConcurrentDictionary<Type, ReportCompoundAttribute?> Cache = new();

    /// <summary>Ordered, directly writable members shown when this value is expanded.</summary>
    public IReadOnlyList<string> Members { get; } = Array.AsReadOnly(members);

    /// <summary>Looks up the model's compound metadata, including nullable value types.</summary>
    public static ReportCompoundAttribute? For(Type type) =>
        Cache.GetOrAdd(Nullable.GetUnderlyingType(type) ?? type, static key => key.GetCustomAttribute<ReportCompoundAttribute>());

    /// <summary>Creates the starting value for a missing intermediate member. Returns null for undeclared types.</summary>
    public static object? CreateDefault(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return For(type)?.Create(type);
    }

    private object Create(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
        var value = type.GetField(defaultMember, flags)?.GetValue(null)
            ?? type.GetProperty(defaultMember, flags)?.GetValue(null)
            ?? type.GetMethod(defaultMember, flags, Type.EmptyTypes)?.Invoke(null, null);
        return type.IsInstanceOfType(value) ? value!
            : throw new InvalidOperationException($"The compound default {type.Name}.{defaultMember} must return {type.Name}.");
    }
}
