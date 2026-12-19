namespace Reporting.DataSources;

/// <summary>Permissions checked separately for each operation, including repeated reads.</summary>
public enum SourceOperation
{
    /// <summary>Expose public metadata.</summary>
    List,
    /// <summary>Permit authoring.</summary>
    Configure,
    /// <summary>Discover columns.</summary>
    Inspect,
    /// <summary>Read a bounded preview.</summary>
    Sample,
    /// <summary>Read production records.</summary>
    Execute
}
