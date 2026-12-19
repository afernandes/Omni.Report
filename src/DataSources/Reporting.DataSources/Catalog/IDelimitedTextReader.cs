using Reporting.Data;

namespace Reporting.DataSources;

/// <summary>Optional local import capability. The caller owns the sample stream.</summary>
public interface IDelimitedTextReader
{
    /// <summary>Reads a bounded sample without contacting a server resource.</summary>
    Task<SourceSnapshot> SampleAsync(Stream stream, DelimitedTextOptions options, string culture,
        int rows, int bytes, CancellationToken cancellationToken);
}
