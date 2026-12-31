using System.Globalization;

namespace Reporting.Globalization;

/// <summary>Resolves exact host and embedded translations before trying parent languages.</summary>
public sealed class ReportMessages
{
    private readonly ReportLanguage _language;
    private readonly CultureInfo _format;
    private readonly Dictionary<(string Key, string Language), ReportTranslation> _entries;

    private readonly Dictionary<string, string> _originals = new(StringComparer.Ordinal);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, MessagePattern> _patterns = new(StringComparer.Ordinal);
    private readonly bool _originalOnly;

    /// <summary>Content language name, empty when rendering the original document.</summary>
    public string Language => _originalOnly ? string.Empty : _language.Language.Name;

    /// <summary>Display culture with the document's monetary symbol.</summary>
    public CultureInfo Culture => _format;

    /// <summary>Uses the original messages without selecting a translation.</summary>
    public static ReportMessages Original(IEnumerable<ReportTranslation> entries, CultureInfo? culture = null,
        IReadOnlyDictionary<string, string>? messages = null) =>
        new(new ReportLanguage("en"), entries, culture, messages, true);

    internal ReportMessages(ReportLanguage language, IEnumerable<ReportTranslation> entries,
        CultureInfo? original, IReadOnlyDictionary<string, string>? messages, bool originalOnly = false)
    {
        _language = language;
        _originalOnly = originalOnly;
        _format = CultureInfo.ReadOnly(language.ResolveFormat(original));
        _entries = Index(entries);
        if (messages is not null)
        {
            foreach (var (key, text) in messages)
            {
                ValidateMessage(key, text);
                _originals.Add(key, text);
            }
        }
        foreach (var entry in _entries.Values)
            _originals.TryAdd(entry.Key, entry.Original);
    }

    /// <summary>Checks a declared message without evaluating expressions.</summary>
    public static void ValidateMessage(string key, string original)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(original);
        if (key.Length > 256 || key.Any(c => !(char.IsLetterOrDigit(c) || c is '_' or '-' or '.')) ||
            original.Length > 16384 || !MessagePattern.Compatible(original, original))
        {
            throw new ArgumentException("Invalid message key or numbered placeholders.", nameof(original));
        }
    }

    /// <summary>Minimum number of positional arguments required by an original message.</summary>
    public static int ArgumentCount(string pattern) => MessagePattern.ArgumentCount(pattern);

    /// <summary>Tests whether the translated pattern preserves all numbered arguments.</summary>
    public static bool IsCompatible(string original, string text) =>
        text.Length <= 16384 && MessagePattern.Compatible(original, text);

    /// <summary>Checks catalog integrity without invoking a translation provider.</summary>
    public static void Validate(IEnumerable<ReportTranslation> entries) => Index(entries);

    private static Dictionary<(string, string), ReportTranslation> Index(IEnumerable<ReportTranslation> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var result = new Dictionary<(string, string), ReportTranslation>();
        foreach (var entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Key);
            ArgumentNullException.ThrowIfNull(entry.Original);
            ArgumentNullException.ThrowIfNull(entry.Text);
            var language = ReportLanguage.Parse(entry.Language).Name;
            if (!result.TryAdd((entry.Key, language), entry))
                throw new ArgumentException($"Duplicate translation for '{entry.Key}' in '{language}'.", nameof(entries));
        }
        return result;
    }

    /// <summary>Resolves literal text. The optional predicate validates the target property's syntax.</summary>
    public string Text(string key, string original, Func<string, bool>? accepts = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(original);
        if (_originalOnly) return original;
        bool found = false;
        for (var culture = _language.Language; culture.Name.Length > 0; culture = culture.Parent)
        {
            var host = _language.Lookup?.Invoke(key, culture);
            if (host is not null && Accept(host, culture)) return host;
            if (!_entries.TryGetValue((key, culture.Name), out var entry)) continue;
            if (entry.Original != original)
            {
                found = true;
                _language.Diagnostic?.Invoke(key, culture.Name, TranslationIssue.Outdated);
            }
            else if (Accept(entry.Text, culture))
            {
                return entry.Text;
            }
        }
        if (!found) _language.Diagnostic?.Invoke(key, _language.Language.Name, TranslationIssue.Missing);
        return original;

        bool Accept(string candidate, CultureInfo culture)
        {
            found = true;
            if (accepts is null || accepts(candidate)) return true;
            _language.Diagnostic?.Invoke(key, culture.Name, TranslationIssue.Invalid);
            return false;
        }
    }

    /// <summary>Resolves a named message and substitutes typed positional arguments only once.</summary>
    public string Tr(string key, params object?[] arguments) =>
        ResolvePattern(key).Render(Culture, arguments);

    /// <summary>Returns the validated pattern for a declared message or a literal fallback key.</summary>
    public string Pattern(string key) => ResolvePattern(key).Source;

    private MessagePattern ResolvePattern(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (_patterns.TryGetValue(key, out var cached)) return cached;
        if (!_originals.TryGetValue(key, out var source))
        {
            return new MessagePattern(Text(key, key, candidate => IsCompatible(key, candidate)));
        }
        return _patterns.GetOrAdd(key, new MessagePattern(Text(key, source, candidate => IsCompatible(source, candidate))));
    }

    /// <summary>Formats a typed value for drawing without changing ambient culture.</summary>
    public string Format(IFormattable value, string? format = null) =>
        value.ToString(format, _format);
}
