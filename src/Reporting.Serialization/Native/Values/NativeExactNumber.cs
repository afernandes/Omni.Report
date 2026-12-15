using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Reporting.Serialization.Native;

internal sealed class NativeExactNumber<T> : JsonConverter<T> where T : struct, INumber<T>
{
    public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        var text = reader.GetString();
        if (T.TryParse(text, style, CultureInfo.InvariantCulture, out var value)
            && value.ToString(null, CultureInfo.InvariantCulture) == text)
        {
            return value;
        }

        throw new JsonException($"Invalid or inexact {type.Name} literal.");
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(null, CultureInfo.InvariantCulture));
}
