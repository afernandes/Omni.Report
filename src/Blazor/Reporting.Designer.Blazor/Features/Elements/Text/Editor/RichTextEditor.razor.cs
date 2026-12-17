using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.ComponentEditing;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Components;

public partial class RichTextEditor
{
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Parameter, EditorRequired] public ComponentEditSession Session { get; set; } = default!;
    [Parameter, EditorRequired] public DesignerState State { get; set; } = default!;
    [Parameter] public EventCallback OnClose { get; set; }
    [Parameter] public EventCallback<string> OnExpression { get; set; }
    [Parameter] public bool Suspended { get; set; }

    private ElementReference _host;
    private DotNetObjectReference<RichTextEditor>? _self;
    private IJSObjectReference? _module;
    private IJSObjectReference? _editor;
    private RichTextDraft _draft = default!;
    private Font _basis = Font.Default;
    private RichSelection _selection = new(null, null, 0, 0, null, null, false, false,
        new RichParagraph([]), false, null, false, false);
    private (string Source, string Name, string Token)[] _fields = [];
    private string _search = "";
    private string? _error;
    private bool _expanded;
    private bool _paragraph;
    private bool _data;
    private bool _saving;
    private bool _restore;
    private bool _disposed;

    protected override void OnInitialized()
    {
        var box = (TextBoxElement)Session.Draft.ToElement();
        _basis = box.Style.Font ?? Font.Default;
        _draft = new RichTextDraft(box);
        var names = State.DataSources.SelectMany(source => source.Fields.Select(field =>
            (Source: source.Name, field.Name))).ToArray();
        var duplicates = names.GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _fields = names.Select(f => (f.Source, f.Name, duplicates.Contains(f.Name) ? $"{f.Source}.{f.Name}" : f.Name)).ToArray();
        _data = _fields.Length > 0;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                _module = await Js.InvokeAsync<IJSObjectReference>("import", "./_content/Reporting.Designer.Blazor/js/designer/richText.js");
                if (_disposed || _module is null) return;
                _self = DotNetObjectReference.Create(this);
                var element = Session.Draft;
                _editor = await _module.InvokeAsync<IJSObjectReference>("create", _host, _draft.Blocks, new
                {
                    family = _basis.Family,
                    size = _basis.Size,
                    flags = (int)_basis.Style,
                    fg = element.ForeColor.ToDefinition(),
                    bg = element.BackgroundColor?.ToDefinition(),
                    align = element.HorizontalAlignment.ToString(),
                    label = T("Formatted text"),
                    edit = T("Edit expression"),
                    fields = _fields.Select(f => f.Token).ToArray()
                }, _self);
            }
            catch (JSException) { _error = "Could not load the text editor."; }
            if (!_disposed) StateHasChanged();
        }
        if (_restore && !Suspended && _editor is not null)
        {
            _restore = false;
            await _editor.InvokeVoidAsync("focus");
        }
    }

    [JSInvokable]
    public Task SelectionChanged(JsonElement state) => InvokeAsync(() =>
    {
        if (_disposed) return;
        _selection = state.Deserialize<RichSelection>(JsonSerializerOptions.Web)!;
        if (_property == "Action.Target" && Action is null) _property = "Style.ForeColor";
        StateHasChanged();
    });

    [JSInvokable]
    public Task EditField(string expression)
    {
        _editingPath = null;
        _editingParameter = null;
        _restore = true;
        return OnExpression.InvokeAsync(expression);
    }

    internal Task ApplyFieldAsync(string value)
    {
        if (_editingPath is { } path) return SetBinding(path, value);
        if (_editingParameter is int index && Action is { } action)
        {
            return UpdateParameter(index, action.Parameters[index] with { Value = value });
        }
        if (TemplateRenderer.TryGetSingleValue(value, out var expression, out var format))
            return Command("field", new { value = expression, format });
        return Command("field", new { value });
    }

    private Task InsertField(string token) => Command("field", new { value = "Fields." + token });

    private async Task Command(string name, object? value = null)
    {
        if (_editor is not null) await _editor.InvokeVoidAsync("command", name, value);
    }

    private static Color? ParseColor(string? color) => color is null ? null : Color.FromHex(color);

    private IEnumerable<(string Key, string Label, double Value)> Distances()
    {
        yield return ("indent", "First line (mm)", _selection.Layout.Indent);
        yield return ("before", "Before (mm)", _selection.Layout.Before);
        yield return ("after", "After (mm)", _selection.Layout.After);
        yield return ("spacing", "Line spacing (mm)", _selection.Layout.Spacing);
    }

    private Task Distance(string key, ChangeEventArgs args) =>
        double.TryParse(args.Value?.ToString(), CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? Command("layout." + key, Math.Clamp(value, key == "indent" ? -100 : 0, 500)) : Task.CompletedTask;

    [JSInvokable]
    public async Task Confirm()
    {
        if (_saving || _editor is null || Suspended || _disposed) return;
        _saving = true;
        try
        {
            var content = Session.Draft.Content;
            await using var reference = await _editor.InvokeAsync<IJSStreamReference>("save");
            await using var stream = await reference.OpenReadStreamAsync(16 * 1024 * 1024);
            var blocks = await JsonSerializer.DeserializeAsync<RichParagraph[]>(stream, JsonSerializerOptions.Web);
            if (blocks is { Length: > 0 })
            {
                _error = ValidateActions(blocks);
                if (_error is not null) return;
                content.Paragraphs = new(_draft.Build(blocks, _basis));
                content.TextRuns = default;
                content.Expression = string.Empty;
            }
            if (_disposed) return;
            _error = Session.Commit(State.ActiveTab);
            if (_error is null) await OnClose.InvokeAsync();
        }
        catch (Exception error) when (error is JSException or JsonException or IOException or FormatException or ArgumentException or InvalidDataException)
        {
            _error = "Could not apply formatted text. Your draft is still open.";
        }
        finally
        {
            _saving = false;
            if (!_disposed) await InvokeAsync(StateHasChanged);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _self?.Dispose();
        try
        {
            if (_editor is not null)
            {
                await _editor.InvokeVoidAsync("destroy");
                await _editor.DisposeAsync();
            }
            if (_module is not null) await _module.DisposeAsync();
        }
        catch (JSDisconnectedException) { }
    }
}
