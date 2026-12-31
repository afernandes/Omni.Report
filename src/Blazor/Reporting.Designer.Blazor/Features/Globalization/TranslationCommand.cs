using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Globalization;

namespace Reporting.Designer.Blazor.Components;

internal sealed class TranslationCommand(ReportDefinitionViewModel report,
    EquatableDictionary<string, string> messages, EquatableArray<string> languages, EquatableArray<ReportTranslation> translations) : IDesignerCommand
{
    private readonly EquatableDictionary<string, string> _previousMessages = report.Messages;
    private readonly EquatableArray<string> _previousLanguages = report.TranslationLanguages;
    private readonly EquatableArray<ReportTranslation> _previousTranslations = report.Translations;

    public string Description => "Globalization";
    public void Execute() => Set(messages, languages, translations);
    public void Undo() => Set(_previousMessages, _previousLanguages, _previousTranslations);

    private void Set(EquatableDictionary<string, string> originals, EquatableArray<string> targets, EquatableArray<ReportTranslation> entries)
    {
        report.Messages = originals;
        report.TranslationLanguages = targets;
        report.Translations = entries;
    }
}
