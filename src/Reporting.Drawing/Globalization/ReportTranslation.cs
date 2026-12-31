namespace Reporting.Globalization;

/// <summary>A translation bound to the original wording at the time of review.</summary>
public sealed record ReportTranslation(string Language, string Key, string Original, string Text);
