namespace Reporting.Globalization;

/// <summary>One review row. A null text is untranslated, while an empty text is intentional.</summary>
public sealed record TranslationDifference(string Language, string Key, string Original, string? Text,
    string? CurrentOriginal, string? CurrentText, TranslationStatus Status)
{
    /// <summary>Only valid translations for a matching original may be merged.</summary>
    public bool CanApply => Status is TranslationStatus.New or TranslationStatus.Changed;
}
