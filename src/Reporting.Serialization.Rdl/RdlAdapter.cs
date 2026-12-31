namespace Reporting.Serialization;

/// <summary>Isolates strict migration and diagnostics for each import or export.</summary>
public sealed class RdlAdapter : IRdlAdapter
{
    public ReportDefinition Import(byte[] content, bool strict) =>
        new RdlExporter { StrictMode = strict }.LoadFromBytes(content);

    public byte[] Export(ReportDefinition definition, bool strict, out IReadOnlyList<string> warnings)
    {
        var serializer = new RdlExporter { StrictMode = strict };
        var bytes = serializer.SaveToBytes(definition);
        warnings = serializer.Warnings;
        return bytes;
    }
}
