using System.Text.Json;
using System.Text.Json.Serialization;
using Reporting.Common;

namespace Reporting.Serialization.Native;

internal sealed class NativeCollections : JsonConverterFactory
{
    public override bool CanConvert(Type type) => type.IsGenericType &&
        (type.GetGenericTypeDefinition() == typeof(EquatableArray<>) ||
         type.GetGenericTypeDefinition() == typeof(EquatableDictionary<,>) && type.GenericTypeArguments[0] == typeof(string));

    public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options)
    {
        var converter = type.GenericTypeArguments.Length == 1 ? typeof(NativeArray<>) : typeof(NativeMap<>);
        return (JsonConverter)Activator.CreateInstance(converter.MakeGenericType(type.GenericTypeArguments[^1]))!;
    }
}
