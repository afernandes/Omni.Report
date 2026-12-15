using Reporting.Components;
using Reporting.Serialization.Native;

namespace Reporting.Serialization;

/// <summary>Maps complete report file suffixes to their codecs, including legacy import formats.</summary>
public static class ReportFormats
{
    public const string PackageExtension = ".omnireport";
    public const string JsonExtension = ".omnireport.json";

    public static IReportSerializer ForFile(string name, ReportComponentCatalog? components = null)
    {
        if (name.EndsWith(JsonExtension, StringComparison.OrdinalIgnoreCase)) return new OmniJsonSerializer(components);
        if (name.EndsWith(PackageExtension, StringComparison.OrdinalIgnoreCase)) return new OmniPackageSerializer(components);
        if (name.EndsWith(".repjson", StringComparison.OrdinalIgnoreCase))
        {
            return new RepJsonSerializer(components ?? ReportComponentCatalog.Empty);
        }
        if (name.EndsWith(".repx", StringComparison.OrdinalIgnoreCase)) return new RepxSerializer(null, components);
        throw new FormatException($"Unsupported report file name '{name}'.");
    }

    /// <summary>Detects an in-memory definition without relying on an extension supplied by the caller.</summary>
    public static ReportDefinition Read(byte[] bytes, ReportComponentCatalog? components = null) =>
        Read(bytes, out _, components);

    /// <summary>Returns the actual suffix alongside the decoded model for in-memory editor sessions.</summary>
    public static ReportDefinition Read(byte[] bytes, out string extension, ReportComponentCatalog? components = null)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ReadOnlySpan<byte> content = bytes;
        extension = PackageExtension;
        if (content.StartsWith("PK"u8)) return new OmniPackageSerializer(components).LoadFromBytes(bytes);
        if (content.StartsWith((ReadOnlySpan<byte>)[0xef, 0xbb, 0xbf])) content = content[3..];
        if (content.TrimStart(" \r\n\t"u8).StartsWith("{"u8))
        {
            var root = NativeJson.Parse(content);
            extension = root.ContainsKey("format") ? JsonExtension : ".repjson";
            return extension == JsonExtension
                ? new OmniJsonSerializer(components).Decode(root)
                : new RepJsonSerializer(components ?? ReportComponentCatalog.Empty).LoadFromBytes(content);
        }
        extension = ".repx";
        return new RepxSerializer(null, components).LoadFromBytes(bytes);
    }

    /// <summary>Loads a persisted definition using an optional host component catalog.</summary>
    public static ReportDefinition Open(string path, ReportComponentCatalog? components = null) =>
        ForFile(path, components).LoadFromFile(path);

    /// <summary>Saves an immutable definition, including one produced by Code First, to the selected format.</summary>
    public static void SaveReport(this ReportDefinition definition, string path, ReportComponentCatalog? components = null) =>
        ForFile(path, components).SaveToFile(definition, path);
}
