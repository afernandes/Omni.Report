using System.Globalization;
using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;

namespace Reporting.Designer.Blazor.Components;

public partial class TranslationDialog
{
    [CascadingParameter] private DesignerState State { get; set; } = default!;
    [Parameter, EditorRequired] public TranslationDraft Draft { get; set; } = default!;
    [Parameter] public EventCallback OnClose { get; set; }

    private string _language = "";
    private string _key = "";
    private string _original = "";
    private bool _editing;
    private bool _messageOpen;
    private bool _invalidMessage;
    private bool _deleteMessage;

    internal static string Example(string key, string original)
    {
        int count = Globalization.ReportMessages.ArgumentCount(original);
        var arguments = Enumerable.Range(0, count).Select(index => $", arg{index}");
        return $"Tr('{key}'{string.Concat(arguments)})";
    }

    private void OpenMessage(ReportMessage? message)
    {
        _editing = message is not null;
        _key = message?.Key ?? "";
        _original = message?.Original ?? "";
        _invalidMessage = _deleteMessage = _confirm = false;
        _messageOpen = true;
    }

    private void SaveMessage()
    {
        if (_deleteMessage)
        {
            Draft.RemoveMessage(Draft.Selected!);
        }
        else if (!Draft.SaveMessage(_key.Trim(), _original, _editing))
        {
            _invalidMessage = true;
            return;
        }
        _filter = _search = "";
        _messageOpen = false;
    }

    private string _search = "";
    private string _filter = "";
    private bool _confirm;
    private bool _error;
    private static readonly string[] Filters = ["Missing", "Translated", "Outdated", "Invalid"];
    private static readonly string[] Cultures = CultureInfo.GetCultures(CultureTypes.AllCultures)
        .Select(c => c.Name).Where(name => name.Length > 0).Order(StringComparer.OrdinalIgnoreCase).ToArray();

    private IEnumerable<ReportMessage> Matches => Draft.Messages.Where(message =>
        (_filter.Length == 0 || Draft.Status(message) == _filter) &&
        (message.Key.Contains(_search, StringComparison.OrdinalIgnoreCase) ||
         message.Original.Contains(_search, StringComparison.CurrentCultureIgnoreCase) ||
         Draft.Find(message)?.Text.Contains(_search, StringComparison.CurrentCultureIgnoreCase) == true));

    private void FilterChanged() => Draft.Selected = Matches.FirstOrDefault();

    private void Add()
    {
        _error = !Draft.Add(_language);
        if (_error) return;
        _language = "";
        _confirm = false;
    }

    private void Remove()
    {
        Draft.Remove();
        _confirm = false;
    }

    private async Task Apply()
    {
        if (Draft.HasInvalid || _confirm || _messageOpen || _review is not null || _reading) return;
        Draft.Apply(State);
        await OnClose.InvokeAsync();
    }
}
