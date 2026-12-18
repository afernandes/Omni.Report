using System.Text.Json;
using System.Text.Json.Serialization;

namespace Reporting.Serialization.Native;

internal sealed class NativeTypes : JsonConverter<Type>
{
    private static readonly Dictionary<string, Type> Types = new(StringComparer.Ordinal)
    {
        ["string"] = typeof(string),
        ["boolean"] = typeof(bool),
        ["int32"] = typeof(int),
        ["int64"] = typeof(long),
        ["double"] = typeof(double),
        ["decimal"] = typeof(decimal),
        ["date"] = typeof(DateOnly),
        ["time"] = typeof(TimeOnly),
        ["dateTime"] = typeof(DateTime),
        ["dateTimeOffset"] = typeof(DateTimeOffset),
        ["guid"] = typeof(Guid),
        ["binary"] = typeof(byte[]),
        ["object"] = typeof(object)
    };

    internal static Type Resolve(string id) => Types.TryGetValue(id, out var type)
        ? type : throw new JsonException($"Unknown report type '{id}'.");

    // Native field types describe the value. Rows can contain null independently of the type identifier.
    internal static string Name(Type type) => Types.FirstOrDefault(pair => pair.Value == (Nullable.GetUnderlyingType(type) ?? type)).Key
        ?? throw new JsonException($"Unsupported report type '{type.Name}'.");

    public override Type Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        Resolve(reader.GetString() ?? "");

    public override void Write(Utf8JsonWriter writer, Type value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Name(value));
}
