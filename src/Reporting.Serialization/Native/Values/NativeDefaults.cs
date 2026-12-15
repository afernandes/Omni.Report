using System.Text.Json;
using System.Text.Json.Nodes;
using Reporting.Parameters;

namespace Reporting.Serialization.Native;

internal static class NativeDefaults
{
    internal static void Write(JsonObject root)
    {
        foreach (var parameter in root.Items("parameters"))
        {
            if (parameter.Take("defaultValueExpression") is { } expression)
            {
                if (parameter.ContainsKey("defaultValue"))
                {
                    throw new JsonException("A parameter cannot have both a literal and a calculated default.");
                }
                parameter["defaultValue"] = expression;
            }
        }
    }

    internal static void Read(JsonObject root)
    {
        foreach (var parameter in root.Items("parameters"))
        {
            if (parameter.ContainsKey("defaultValueExpression"))
            {
                throw new JsonException("Use defaultValue for calculated defaults.");
            }
            if (parameter["defaultValue"] is JsonObject)
            {
                parameter["defaultValueExpression"] = parameter.Take("defaultValue");
            }
            else if (parameter["defaultValue"] is JsonArray && (bool?)parameter["allowMultiple"] != true)
            {
                throw new JsonException("An array default requires allowMultiple.");
            }
            else if (parameter.ContainsKey("defaultValue") && parameter["defaultValue"] is null && (bool?)parameter["nullable"] != true)
            {
                throw new JsonException("A null default requires nullable.");
            }
        }
    }

    internal static ReportParameter Restore(ReportParameter parameter, JsonSerializerOptions options)
    {
        if (parameter.DefaultValue is not JsonElement value) return parameter;
        var type = value.ValueKind == JsonValueKind.Array ? parameter.ValueType.MakeArrayType() : parameter.ValueType;
        return parameter with { DefaultValue = value.Deserialize(type, options) };
    }
}
