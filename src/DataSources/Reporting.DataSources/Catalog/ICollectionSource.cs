namespace Reporting.DataSources;

/// <summary>Optional nested collection selectors available during discovery.</summary>
public interface ICollectionSource
{
    /// <summary>Selectable paths relative to the document root.</summary>
    IReadOnlyList<string> Collections { get; }
}
