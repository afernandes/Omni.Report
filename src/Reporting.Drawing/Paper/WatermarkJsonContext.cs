using System.Text.Json.Serialization;

namespace Reporting.Paper;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PageForm))]
[JsonSerializable(typeof(PageWatermark))]
internal partial class WatermarkJsonContext : JsonSerializerContext
{
}
