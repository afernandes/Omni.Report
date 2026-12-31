using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Globalization;
using Reporting.Layout;

namespace Reporting.Designer.Blazor.Components;

public sealed class TranslationDraft
{
    private readonly Dictionary<(string Language, string Key), ReportTranslation> _entries = [];
    private readonly Dictionary<string, ReportMessage> _messages;
    internal List<string> Languages { get; }
    internal IReadOnlyList<ReportMessage> Messages { get; private set; }

    internal bool SaveMessage(string key, string original, bool editing)
    {
        try { ReportMessages.ValidateMessage(key, original); }
        catch (ArgumentException) { return false; }
        if (string.IsNullOrWhiteSpace(original) || key.Any(char.IsWhiteSpace) ||
            (_messages.TryGetValue(key, out var current) && (!editing || !current.IsPattern)))
        {
            return false;
        }
        Selected = new ReportMessage(key, original, IsPattern: true);
        _messages[key] = Selected;
        Messages = _messages.Values.ToArray();
        return true;
    }

    internal void RemoveMessage(ReportMessage item)
    {
        if (!item.IsPattern) return;
        _messages.Remove(item.Key);
        foreach (var key in _entries.Keys.Where(k => k.Key == item.Key).ToArray())
            _entries.Remove(key);
        Messages = _messages.Values.ToArray();
        Selected = Messages.FirstOrDefault();
    }
    internal ReportMessage? Selected { get; set; }
    internal string Language { get; set; }
    internal IEnumerable<ReportTranslation> Entries => _entries.Values;

    internal TranslationDraft(ReportDefinition definition, string? key = null, string? language = null)
    {
        Messages = definition.DiscoverMessages();
        _messages = Messages.ToDictionary(item => item.Key);
        Selected = Messages.FirstOrDefault(item => item.Key == key) ?? Messages.FirstOrDefault();
        foreach (var entry in definition.Translations)
            _entries.Add((Normalize(entry.Language), entry.Key), entry);
        Languages = definition.TranslationLanguages.Select(Normalize).Concat(_entries.Keys.Select(k => k.Language))
            .Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList();
        Language = language is not null && Languages.Contains(language) ? language : Languages.FirstOrDefault() ?? "";
    }

    private static string Normalize(string name) => new ReportLanguage(name).Language.Name;

    internal bool Add(string name)
    {
        try
        {
            var culture = Normalize(name.Trim());
            if (Languages.Contains(culture)) return false;
            Languages.Add(culture);
            Language = culture;
            return true;
        }
        catch (ArgumentException) { return false; }
    }

    internal void Remove()
    {
        Languages.Remove(Language);
        foreach (var key in _entries.Keys.Where(k => k.Language == Language).ToArray())
            _entries.Remove(key);
        Language = Languages.FirstOrDefault() ?? "";
    }

    internal ReportTranslation? Find(ReportMessage message) => _entries.GetValueOrDefault((Language, message.Key));

    internal string Status(ReportMessage message)
    {
        var entry = Find(message);
        if (entry is null) return "Missing";
        if (entry.Original != message.Original) return "Outdated";
        return message.Accepts(entry.Text) ? "Translated" : "Invalid";
    }

    internal void Edit(ReportMessage message, string? text)
    {
        if (Language.Length == 0) return;
        if (text is null)
        {
            _entries.Remove((Language, message.Key));
            return;
        }
        _entries[(Language, message.Key)] = new(Language, message.Key, message.Original, text);
    }

    internal TranslationCatalog Catalog() => Messages.GetTranslationCatalog(Entries, Languages);

    internal void Merge(TranslationCatalog catalog)
    {
        foreach (var language in catalog.Languages)
            if (!Languages.Contains(language)) Languages.Add(language);
        foreach (var entry in catalog.Entries)
            _entries[(entry.Language, entry.Key)] = entry;
        if (Language.Length == 0) Language = Languages.FirstOrDefault() ?? "";
    }

    internal bool HasInvalid => _entries.Any(pair =>
        _messages.TryGetValue(pair.Key.Key, out var message) &&
        message.Original == pair.Value.Original && !message.Accepts(pair.Value.Text));

    internal void Apply(DesignerState state)
    {
        if (HasInvalid) throw new InvalidOperationException("Invalid translation placeholders.");
        var originals = new EquatableDictionary<string, string>(Messages.Where(m => m.IsPattern)
            .ToDictionary(m => m.Key, m => m.Original, StringComparer.Ordinal));
        var translations = EquatableArray.From(Entries);
        var current = state.Report.TranslationLanguages;
        var targets = EquatableArray.From(Languages.Where(language =>
            current.Contains(language, StringComparer.OrdinalIgnoreCase) ||
            !Entries.Any(entry => entry.Language.Equals(language, StringComparison.OrdinalIgnoreCase))));
        if (!originals.Equals(state.Report.Messages) || !translations.Equals(state.Report.Translations) || !targets.Equals(current))
            state.History.Push(new TranslationCommand(state.Report, originals, targets, translations));
    }
}
