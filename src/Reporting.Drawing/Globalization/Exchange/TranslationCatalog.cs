namespace Reporting.Globalization;

/// <summary>Immutable exchange snapshot for reports and independent Canvas drawings.</summary>
public sealed class TranslationCatalog
{
    private readonly Dictionary<string, TranslationSource> _sources;
    private readonly Dictionary<(string Language, string Key), ReportTranslation> _entries = [];

    /// <summary>Existing translations, including any retained for previous originals.</summary>
    public IReadOnlyList<ReportTranslation> Entries { get; }

    /// <summary>Target languages, including newly created empty catalogs.</summary>
    public IReadOnlyList<string> Languages { get; }

    /// <summary>Creates a snapshot without invoking external translation providers.</summary>
    public TranslationCatalog(IEnumerable<TranslationSource> sources, IEnumerable<ReportTranslation>? entries = null,
        IEnumerable<string>? languages = null)
    {
        _sources = sources.ToDictionary(source => source.Key, StringComparer.Ordinal);
        foreach (var source in _sources.Values)
            TranslationRules.ValidateRow(source.Key, source.Original, null);

        var targets = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var language in languages ?? []) targets.Add(TranslationRules.Normalize(language));
        foreach (var entry in entries ?? [])
        {
            var language = TranslationRules.Normalize(entry.Language);
            TranslationRules.ValidateRow(entry.Key, entry.Original, entry.Text);
            ArgumentNullException.ThrowIfNull(entry.Text);
            targets.Add(language);
            _entries.Add((language, entry.Key), entry with { Language = language });
        }
        Languages = Array.AsReadOnly(targets.ToArray());
        Entries = Array.AsReadOnly(_entries.Values.ToArray());
    }

    /// <summary>Exports all targets or a single language, including untranslated originals.</summary>
    public byte[] ExportJson(string? language = null) => TranslationJson.Write(ExportRows(language));

    /// <summary>Maximum number of language and key pairs in a single exchange.</summary>
    public const int MaxRows = 20000;

    /// <summary>Enumerates a stable snapshot, preserving the reviewed wording of outdated translations.</summary>
    public IEnumerable<TranslationDifference> ExportRows(string? language = null)
    {
        IReadOnlyList<string> targets = language is null ? Languages : [TranslationRules.Normalize(language)];
        if ((long)targets.Count * _sources.Count > MaxRows)
            throw new InvalidDataException("Too many translation rows.");

        var ordered = _sources.Values.OrderBy(source => source.Key, StringComparer.Ordinal).ToArray();
        foreach (var target in targets)
        {
            foreach (var source in ordered)
            {
                _entries.TryGetValue((target, source.Key), out var current);
                yield return Compare(target, source.Key, current?.Original ?? source.Original, current?.Text);
            }
        }
    }

    /// <summary>Checks all rows against trusted originals before allowing a selective merge.</summary>
    public TranslationReview ReviewRows(IEnumerable<TranslationRow> input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var rows = new List<TranslationDifference>();
        var seen = new HashSet<(string, string)>();
        foreach (var item in input)
        {
            if (rows.Count >= MaxRows) throw new InvalidDataException("Too many translation rows.");
            string language;
            try
            {
                language = TranslationRules.Normalize(item.Language);
                TranslationRules.ValidateRow(item.Key, item.Original, item.Text);
            }
            catch (ArgumentException error)
            {
                throw new InvalidDataException("Invalid translation row.", error);
            }
            if (!seen.Add((language, item.Key))) throw new InvalidDataException("Duplicate language and key.");
            rows.Add(Compare(language, item.Key, item.Original, item.Text));
        }
        return new TranslationReview(this, rows);
    }

    /// <summary>Validates the entire file before producing any selectable changes.</summary>
    public TranslationReview ReviewJson(ReadOnlyMemory<byte> json) => TranslationJson.Read(json, this);

    private TranslationDifference Compare(string language, string key, string original, string? text)
    {
        _sources.TryGetValue(key, out var source);
        _entries.TryGetValue((language, key), out var current);
        var status = source is null ? TranslationStatus.Orphaned
            : source.Original != original ? TranslationStatus.Outdated
            : text is null ? TranslationStatus.Missing
            : source.Accepts?.Invoke(text) == false ? TranslationStatus.Invalid
            : current is null ? TranslationStatus.New
            : current.Text == text && current.Original == original ? TranslationStatus.Unchanged
            : TranslationStatus.Changed;
        return new(language, key, original, text, source?.Original, current?.Text, status);
    }

    internal TranslationCatalog Merge(IEnumerable<TranslationDifference> changes)
    {
        var merged = new Dictionary<(string, string), ReportTranslation>(_entries);
        foreach (var row in changes)
            merged[(row.Language, row.Key)] = new(row.Language, row.Key, row.Original, row.Text!);
        return new(_sources.Values, merged.Values, Languages);
    }
}
