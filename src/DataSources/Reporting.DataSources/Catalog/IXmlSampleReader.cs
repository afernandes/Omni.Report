namespace Reporting.DataSources;

/// <summary>Optional XML discovery for author-provided streams. The caller retains ownership.</summary>
public interface IXmlSampleReader
{
    /// <summary>Inspects a bounded XML document and returns the selected rows and collection paths.</summary>
    Task<SourceSnapshot> SampleAsync(Stream stream, string collection, int rows, int bytes, CancellationToken token);
}
