using System.Text.Json;
using Reporting.Components;
using Reporting.Serialization.Native;

namespace Reporting.Serialization;

/// <summary>Single-layout Omni.Report package with detached resources and no execution on open.</summary>
public sealed class OmniPackageSerializer : IReportSerializer
{
    private readonly ReportPackageLimits _limits;
    private readonly OmniJsonSerializer _json;

    public OmniPackageSerializer(ReportComponentCatalog? components = null, ReportPackageLimits? limits = null,
        IEnumerable<OmniMigration>? migrations = null)
    {
        _limits = limits ?? new();
        _limits.Validate();
        _json = new OmniJsonSerializer(components, migrations);
    }

    public string Format => PackageManifest.Format;
    public string FileExtension => ".omnireport";

    public void Save(ReportDefinition definition, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stream);
        PackageDefinition.Create(_json.Encode(definition), _limits).Write(stream);
    }

    public ReportDefinition Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            return _json.Decode(PackageDefinition.Read(PackageEntries.Open(stream, _limits)));
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or InvalidOperationException or ArgumentException)
        {
            throw new FormatException($"Invalid Omni.Report package: {ex.Message}", ex);
        }
    }
}
