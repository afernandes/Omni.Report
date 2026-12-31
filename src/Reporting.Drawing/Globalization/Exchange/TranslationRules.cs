namespace Reporting.Globalization;

internal static class TranslationRules
{
    internal static string Normalize(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 85 ||
            name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
        {
            throw new ArgumentException("Invalid language.", nameof(name));
        }
        var culture = ReportLanguage.Parse(name).Name;
        if (culture.Length == 0 || !culture.Equals(name, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Invalid language.", nameof(name));
        return culture;
    }

    internal static void ValidateRow(string key, string original, string? text)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 1024 || key.Trim() != key || key.Any(char.IsControl) ||
            original is null || original.Length > 16384 || text?.Length > 16384)
        {
            throw new ArgumentException("Invalid translation key or text length.");
        }
    }
}
