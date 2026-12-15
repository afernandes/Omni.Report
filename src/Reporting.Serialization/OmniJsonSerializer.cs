using System.Text.Json;
using System.Text.Json.Nodes;
using Reporting.Components;
using Reporting.Serialization.Native;

namespace Reporting.Serialization;

/// <summary>Reads and writes standalone, single-layout Omni.Report definitions.</summary>
public sealed class OmniJsonSerializer : IReportSerializer
{
    private readonly JsonSerializerOptions _options;

    private readonly NativeMigrations _migrations;

    public OmniJsonSerializer(ReportComponentCatalog? components = null, IEnumerable<OmniMigration>? migrations = null)
    {
        _options = NativeOptions.Create(components ?? ReportComponentCatalog.Empty);
        _migrations = new NativeMigrations(migrations);
    }

    public string Format => NativeDocument.Format;
    public string FileExtension => ".omnireport.json";

    public void Save(ReportDefinition definition, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stream);
        stream.Write(NativeJson.Encode(Encode(definition)));
    }

    internal JsonObject Encode(ReportDefinition definition) => NativeDocument.Write(definition, _options);

    public ReportDefinition Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var bytes = PackageEntries.ReadBounded(stream, new ReportPackageLimits().MaxTotalBytes);
        return Decode(NativeJson.Parse(bytes));
    }

    internal ReportDefinition Decode(JsonObject root)
    {
        try
        {
            _migrations.Upgrade(root);
            return NativeDocument.Read(root, _options);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        {
            throw new FormatException($"Invalid Omni.Report definition: {ex.Message}", ex);
        }
    }
}
