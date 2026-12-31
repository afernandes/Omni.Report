namespace Reporting.Serialization;

/// <summary>Optional definition interchange supplied by the RDL extension.</summary>
public interface IRdlAdapter
{
    ReportDefinition Import(byte[] content, bool strict);
    byte[] Export(ReportDefinition definition, bool strict, out IReadOnlyList<string> warnings);
}
