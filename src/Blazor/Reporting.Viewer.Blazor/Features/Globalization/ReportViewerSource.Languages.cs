using System.Diagnostics.CodeAnalysis;
using Reporting.Globalization;
using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

public sealed partial class ReportViewerSource
{
    private readonly Func<ReportLanguage?, IReadOnlyDictionary<string, object?>, CancellationToken, Task<PreparedReport>>? _prepare;
    private readonly ReportDefinition? _definition;

    /// <summary>Creates a conventional single-language source.</summary>
    public ReportViewerSource() { }

    /// <summary>Creates a regenerable report. Supply languages to restrict the choices or provide external catalogs.
    /// The callback receives null for the original and must return a fresh document on every run.</summary>
    [SetsRequiredMembers]
    public ReportViewerSource(ReportDefinition definition,
        Func<ReportLanguage?, IReadOnlyDictionary<string, object?>, CancellationToken, Task<PreparedReport>> prepare,
        IEnumerable<ReportLanguage>? languages = null, ReportLanguage? initialLanguage = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(prepare);
        _definition = definition;
        _prepare = prepare;
        Parameters = definition.Parameters;
        Languages = Choices(languages ?? definition.TranslationLanguages
            .Concat(definition.Translations.Select(entry => entry.Language))
            .Distinct(StringComparer.OrdinalIgnoreCase).Select(name => new ReportLanguage(name)), initialLanguage);
        InitialLanguage = initialLanguage;
        PrepareAsync = (values, token) => prepare(initialLanguage?.ForExecution(), values, token);
    }

    /// <summary>Creates a regenerable Canvas source. The callback draws again with the selected catalog.</summary>
    [SetsRequiredMembers]
    public ReportViewerSource(TranslationCatalog catalog, Func<ReportMessages, CancellationToken, Task<RenderedReport>> draw,
        IEnumerable<ReportLanguage>? languages = null, ReportLanguage? initialLanguage = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(draw);
        Parameters = [];
        Languages = Choices(languages ?? catalog.Languages.Select(name => new ReportLanguage(name)), initialLanguage);
        InitialLanguage = initialLanguage;
        _prepare = async (language, _, token) =>
        {
            var messages = language?.Bind(catalog.Entries) ?? ReportMessages.Original(catalog.Entries);
            var drawing = await draw(messages, token);
            return PreparedReport.FromRenderedReport(drawing with
            {
                Globalization = DocumentGlobalization.FromMessages(messages)
            }, cancellationToken: token);
        };
        PrepareAsync = (values, token) => _prepare(initialLanguage?.ForExecution(), values, token);
    }

    /// <summary>Allowed content languages for this source, independent of the interface culture.</summary>
    public IReadOnlyList<ReportLanguage> Languages { get; } = [];

    /// <summary>Starting language, or null to use original text.</summary>
    public ReportLanguage? InitialLanguage { get; }

    internal ReportMessages? PromptMessages(ReportLanguage? language) =>
        language is null ? null : _definition?.BindMessages(language);

    internal Task<PreparedReport> PrepareInLanguageAsync(ReportLanguage? language,
        IReadOnlyDictionary<string, object?> values, CancellationToken token) =>
        _prepare is null ? PrepareAsync(values, token) : _prepare(language, values, token);

    private static IReadOnlyList<ReportLanguage> Choices(IEnumerable<ReportLanguage> languages, ReportLanguage? initial)
    {
        var choices = languages.ToDictionary(item => item.Language.Name, StringComparer.OrdinalIgnoreCase);
        if (initial is not null) choices[initial.Language.Name] = initial;
        return Array.AsReadOnly(choices.Values.OrderBy(item => item.Language.Name, StringComparer.Ordinal).ToArray());
    }
}
