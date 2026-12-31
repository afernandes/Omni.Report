using Reporting.Globalization;

namespace Reporting.Viewer.Blazor;

public partial class ReportViewer
{
    private ReportLanguage? _contentLanguage;
    private ReportLanguage? _promptLanguage;
    private ReportMessages? _promptMessages;
    /// <summary>Recorded metadata of the document currently being read, including opened REPDOC files.</summary>
    public Layout.DocumentGlobalization? DocumentCulture => ActivePreparedReport is { } active
        ? active.Globalization : Report?.Globalization;

    private string LanguageCode => _contentLanguage?.Language.Name ?? string.Empty;

    private async Task ChangeLanguageAsync(string code)
    {
        if (InteractionBusy || _parametersOpen || _excelOpen || _history.Count != 0 ||
            Source is not { Languages.Count: > 0 } source || code == LanguageCode)
        {
            return;
        }

        var requested = source.Languages.FirstOrDefault(item => item.Language.Name == code);
        if (requested is null && !string.IsNullOrEmpty(code)) return;
        if (_source is null && HasEditableParameters)
        {
            _contentLanguage = requested;
            _lastError = null;
            return;
        }

        var bound = source.BindFixedValues(_appliedValues ?? source.StartingValues());
        if (await ExecuteAsync(token => source.PrepareInLanguageAsync(requested?.ForExecution(), bound, token),
            openDetail: false, changingLanguage: true))
        {
            _contentLanguage = requested;
            _appliedValues = bound;
        }
    }
}
