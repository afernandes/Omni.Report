using Reporting.Designer.Blazor.Components;
using Reporting.Globalization;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private TranslationDraft? _translationEditor;

    internal void OpenTranslations(string? key)
    {
        _translationEditor = new TranslationDraft(State.BuildDefinition(), key, State.ActiveTab.PreviewLanguage);
        StateHasChanged();
    }

    private void CloseTranslations()
    {
        _translationEditor = null;
        _focusRootPending = true;
    }

    private ReportLanguage? PreviewContentLanguage
    {
        get
        {
            var selected = State.ActiveTab.PreviewLanguage;
            if (selected is null) return ContentLanguage;
            if (selected.Length == 0) return null;
            if (!State.Report.TargetLanguages().Contains(selected, StringComparer.OrdinalIgnoreCase))
                return ContentLanguage;
            return new ReportLanguage(selected, ContentLanguage?.FormatCulture?.Name)
            {
                Lookup = ContentLanguage?.Lookup,
                Diagnostic = ContentLanguage?.Diagnostic,
                CurrencySymbol = ContentLanguage?.CurrencySymbol
            };
        }
    }

    internal async Task ChangePreviewLanguageAsync(string language)
    {
        if (_output.IsBusy) return;
        var tab = State.ActiveTab;
        var prior = tab.PreviewLanguage;
        tab.PreviewLanguage = language == "default" ? null : language;
        if (await PreviewAsync() is null && tab == State.ActiveTab)
            tab.PreviewLanguage = prior;
        StateHasChanged();
    }
}
