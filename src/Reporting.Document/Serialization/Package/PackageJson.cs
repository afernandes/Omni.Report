using System.Text.Json;
using Reporting.Layout.Primitives;
using System.Text.Json.Serialization;

namespace Reporting.Layout.Internal;

internal static class PackageJson
{
    internal const string Format = "Omni.Report.Document";
    internal const int Version = 4;
    internal const int FormVersion = 5;
    internal static readonly JsonSerializerOptions Options = CreateOptions();

    internal static string ImageName(string hash) => $"wm/{hash}";

    internal static string PageName(int index) => FormattableString.Invariant($"pages/{index:D6}.json");

    internal static T Parse<T>(byte[] data) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(data, Options) ?? throw new InvalidDataException("Missing document content.");
        }
        catch (Exception error) when (IsContentError(error))
        {
            throw new InvalidDataException("Invalid report document content.", error);
        }
    }

    internal static bool IsContentError(Exception error) =>
        error is JsonException or NotSupportedException or FormatException or ArgumentException
            or OverflowException or InvalidOperationException or KeyNotFoundException;

    private static JsonSerializerOptions CreateOptions()
    {
        // The temporary page cache keeps export metadata. The portable v4 contract does not.
        var options = PreparedPageSerializer.CreateOptions(info =>
        {
            if (info.Type == typeof(DrawRectanglePrimitive))
            {
                info.Properties.Single(p => p.Name == "bounds").IsRequired = true;
                return;
            }
            if (info.Type != typeof(DrawTextPrimitive)) return;
            for (int i = info.Properties.Count - 1; i >= 0; i--)
            {
                if (info.Properties[i].AttributeProvider is System.Reflection.PropertyInfo
                    {
                        Name: nameof(DrawTextPrimitive.RowRole) or nameof(DrawTextPrimitive.ValueFormat)
                            or nameof(DrawTextPrimitive.ValueCultureName)
                    })
                {
                    info.Properties.RemoveAt(i);
                }
            }
        });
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
