namespace Reporting.Globalization;

/// <summary>Read-only comparison against the snapshot used to load the exchange file.</summary>
public sealed class TranslationReview
{
    private readonly TranslationCatalog _catalog;

    internal TranslationReview(TranslationCatalog catalog, List<TranslationDifference> rows)
    {
        _catalog = catalog;
        Rows = rows.AsReadOnly();
    }

    /// <summary>Includes blocked, missing and unchanged rows so callers can explain exclusions.</summary>
    public IReadOnlyList<TranslationDifference> Rows { get; }

    /// <summary>Returns a new catalog. Only selected, applicable rows are replaced. No entries are deleted.</summary>
    public TranslationCatalog Apply(Func<TranslationDifference, bool>? select = null) =>
        _catalog.Merge(Rows.Where(row => row.CanApply && (select?.Invoke(row) ?? true)));
}
