namespace Reporting.Layout;

/// <summary>Identifies the provider that failed while preparing an expression test.</summary>
public sealed class ExpressionSourceReadException : Exception
{
    internal ExpressionSourceReadException(string sourceName, Exception inner)
        : base($"Could not read report data source '{sourceName}'.", inner) => SourceName = sourceName;

    /// <summary>Author-defined name of the unavailable data source.</summary>
    public string SourceName { get; }
}
