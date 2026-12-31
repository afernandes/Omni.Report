using System.Globalization;

namespace Reporting.Globalization;

/// <summary>Immutable content and display options for a single execution, independent of UI culture.</summary>
public sealed class ReportLanguage
{
    /// <summary>Creates a content language with an optional independent display culture.</summary>
    public ReportLanguage(string language, string? formatCulture = null)
    {
        Language = Parse(language);
        FormatCulture = formatCulture is null ? null : CultureInfo.GetCultureInfo(formatCulture, predefinedOnly: true);
    }

    /// <summary>The requested language of the document.</summary>
    public CultureInfo Language { get; }

    /// <summary>Display culture override. Null preserves the definition's formatting.</summary>
    public CultureInfo? FormatCulture { get; }

    /// <summary>Optional currency label for display. Does not convert amounts.</summary>
    public string? CurrencySymbol { get; init; }

    /// <summary>Uses the original monetary unit even when other regional conventions change.</summary>
    public CultureInfo ResolveFormat(CultureInfo? original)
    {
        original ??= CultureInfo.GetCultureInfo("pt-BR");
        var format = FormatCulture ?? original;
        var symbol = CurrencySymbol ?? original.NumberFormat.CurrencySymbol;
        if (format.NumberFormat.CurrencySymbol == symbol) return format;
        var copy = (CultureInfo)format.Clone();
        copy.NumberFormat.CurrencySymbol = symbol;
        return CultureInfo.ReadOnly(copy);
    }

    /// <summary>Returns an exact-culture translation or null if absent. Empty means intentionally blank.</summary>
    public Func<string, CultureInfo, string?>? Lookup { get; init; }

    /// <summary>Optional per-execution diagnostic callback. Does not disclose message contents.</summary>
    public Action<string, string, TranslationIssue>? Diagnostic { get; init; }

    /// <summary>Shares exact host lookups within one execution, including its parameter dialog.</summary>
    public ReportLanguage ForExecution()
    {
        if (Lookup is null) return this;
        var values = new Dictionary<(string Key, string Culture), string?>();
        return new ReportLanguage(Language.Name, FormatCulture?.Name)
        {
            CurrencySymbol = CurrencySymbol,
            Diagnostic = Diagnostic,
            Lookup = (key, culture) =>
            {
                lock (values)
                {
                    var id = (key, culture.Name);
                    if (values.TryGetValue(id, out var cached)) return cached;
                    var value = Lookup(key, culture);
                    // Dynamic keys can originate from unbounded row data. Keep the first catalog entries.
                    if (values.Count < TranslationCatalog.MaxRows && key.Length <= 1024 && value is not { Length: > 16384 })
                    {
                        values[id] = value;
                    }
                    return value;
                }
            }
        };
    }

    /// <summary>Indexes local entries for reuse by a single document or Canvas drawing.</summary>
    public ReportMessages Bind(IEnumerable<ReportTranslation> translations, CultureInfo? original = null,
        IReadOnlyDictionary<string, string>? messages = null) =>
        new(ForExecution(), translations, original, messages);

    internal static CultureInfo Parse(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return CultureInfo.GetCultureInfo(name, predefinedOnly: true);
    }
}
