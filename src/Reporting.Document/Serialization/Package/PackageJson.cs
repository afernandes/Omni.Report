using System.Text.Json;
using System.Text.Json.Serialization;

namespace Reporting.Layout.Internal;

internal static class PackageJson
{
    internal const string Format = "Omni.Report.Document";
    internal const int Version = 3;
    internal static readonly JsonSerializerOptions Options = CreateOptions();

    internal static string PageName(int index) => FormattableString.Invariant($"pages/{index:D6}.json");

    internal static T Parse<T>(byte[] data) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(data, Options) ?? throw new InvalidDataException("Missing document content.");
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or FormatException
            or ArgumentException or OverflowException or InvalidOperationException or KeyNotFoundException)
        {
            throw new InvalidDataException("Invalid report document content.", error);
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = PreparedPageSerializer.CreateOptions();
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.IgnoreReadOnlyProperties = true;
        options.RespectRequiredConstructorParameters = true;
        options.RespectNullableAnnotations = true;
        options.AllowDuplicateProperties = false;
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.Converters.Add(new PreparedArrayConverter<PaginationDiagnostic>());
        return options;
    }
}
