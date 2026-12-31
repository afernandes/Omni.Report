using Reporting.Common;
using Reporting.Globalization;

namespace Reporting.Layout;

/// <summary>Adapts report discovery and placeholder validation to the shared exchange catalog.</summary>
public static class ReportTranslationExchange
{
    /// <summary>Captures the originals and local translations of an authored report.</summary>
    public static TranslationCatalog GetTranslationCatalog(this ReportDefinition definition) =>
        definition.DiscoverMessages().GetTranslationCatalog(definition.Translations, definition.TranslationLanguages);

    /// <summary>Captures a draft, including unsaved original messages and target languages.</summary>
    public static TranslationCatalog GetTranslationCatalog(this IEnumerable<ReportMessage> messages,
        IEnumerable<ReportTranslation> entries, IEnumerable<string> languages) =>
        new(messages.Select(message => new TranslationSource(message.Key, message.Original, message.Accepts)),
            entries, languages);

    /// <summary>Reviews spreadsheet rows against this definition before applying selected changes.</summary>
    public static ReportDefinition ImportTranslations(this ReportDefinition definition, IEnumerable<TranslationRow> rows,
        Func<TranslationDifference, bool>? select = null)
    {
        var catalog = definition.GetTranslationCatalog().ReviewRows(rows).Apply(select);
        return definition with { Translations = EquatableArray.From(catalog.Entries) };
    }

    /// <summary>Returns a new report after reviewing the file against this definition's own originals.</summary>
    public static ReportDefinition ImportTranslations(this ReportDefinition definition, ReadOnlyMemory<byte> json,
        Func<TranslationDifference, bool>? select = null)
    {
        var catalog = definition.GetTranslationCatalog().ReviewJson(json).Apply(select);
        return definition with { Translations = EquatableArray.From(catalog.Entries) };
    }
}
