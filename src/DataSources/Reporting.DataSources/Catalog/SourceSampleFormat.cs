namespace Reporting.DataSources;

/// <summary>Local sample editor offered for a resource, independently of its provider key.</summary>
public enum SourceSampleFormat
{
    /// <summary>Samples must come from the registered resource.</summary>
    None,
    /// <summary>JSON file or text.</summary>
    Json,
    /// <summary>Delimited file or text.</summary>
    Delimited,
    /// <summary>XML file or text.</summary>
    Xml
}
