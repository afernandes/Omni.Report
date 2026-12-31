namespace Reporting.Globalization;

/// <summary>Comparison of an incoming translation with the current catalog.</summary>
public enum TranslationStatus
{
    /// <summary>No local translation exists.</summary>
    New,
    /// <summary>Replaces an existing translation.</summary>
    Changed,
    /// <summary>Already matches the local translation.</summary>
    Unchanged,
    /// <summary>The author changed the original.</summary>
    Outdated,
    /// <summary>The key no longer exists.</summary>
    Orphaned,
    /// <summary>The translation violates its placeholder policy.</summary>
    Invalid,
    /// <summary>No translation was supplied.</summary>
    Missing
}
