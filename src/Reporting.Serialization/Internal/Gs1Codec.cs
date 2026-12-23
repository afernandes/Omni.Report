using System.Text.Json;
using Reporting.Elements;

namespace Reporting.Serialization.Internal;

internal static class Gs1Codec
{
    private static readonly JsonSerializerOptions Options = Native.NativeOptions.Create(Components.ReportComponentCatalog.Empty);

    internal static string Write(Gs1Definition definition) => JsonSerializer.Serialize(definition, Options);

    internal static Gs1Definition? Read(string? json) => json is null ? null :
        JsonSerializer.Deserialize<Gs1Definition>(json, Options) ?? throw new InvalidDataException("Missing GS1 settings.");
}
