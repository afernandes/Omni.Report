namespace Reporting.Globalization;

/// <summary>Explains why a requested translation was not used. Empty translations are valid.</summary>
public enum TranslationIssue
{
    /// <summary>No entry in the requested language or its parents.</summary>
    Missing,
    /// <summary>The original wording changed after translation.</summary>
    Outdated,
    /// <summary>A required placeholder changed or the translation is malformed.</summary>
    Invalid
}
