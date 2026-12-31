namespace Reporting.Globalization;

/// <summary>A trusted original and its optional placeholder policy, supplied by the author.</summary>
public sealed record TranslationSource(string Key, string Original, Func<string, bool>? Accepts = null)
{
    /// <summary>Creates a Canvas source with positional arguments.</summary>
    public static TranslationSource Pattern(string key, string original)
    {
        ReportMessages.ValidateMessage(key, original);
        return new(key, original, text => ReportMessages.IsCompatible(original, text));
    }
}
