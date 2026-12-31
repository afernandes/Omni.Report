namespace Reporting.Globalization;

/// <summary>An exchange row before comparison. Null means pending and empty means intentionally blank.</summary>
public sealed record TranslationRow(string Language, string Key, string Original, string? Text);
