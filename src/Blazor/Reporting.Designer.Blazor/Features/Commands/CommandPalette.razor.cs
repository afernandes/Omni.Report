using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.PropertyEditing.Search;

namespace Reporting.Designer.Blazor.Components;

public partial class CommandPalette
{
    [Parameter] public bool Visible { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }
    [Parameter] public EventCallback<string> OnExecute { get; set; }
    [Parameter] public bool PropertiesOnly { get; set; }
    [Parameter] public Func<Task<IReadOnlyList<DesignerCommand>>>? LoadProperties { get; set; }
    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>The Designer's command list — the same one the menus render, so the palette can reach every action.</summary>
    [Parameter] public IReadOnlyList<DesignerCommand> Commands { get; set; } = [];

    private string _query = string.Empty;
    private IReadOnlyList<DesignerCommand> _properties = [];
    private int _index;
    private int _session;
    private string? _scrollTo;
    private readonly string _listId = $"palette-{Guid.NewGuid():N}";
    private ElementReference _list;
    private ElementReference _input;
    private string SearchLabel => T(PropertiesOnly ? "Search properties" : "Search commands or properties…");
    private string? OptionId(DesignerCommand? command) => command is null ? null : $"{_listId}-{command.Id}";

    // True from the start so a palette first rendered already open is focused too.
    private bool _focusPending = true;

    protected override void OnParametersSet()
    {
        // `autofocus` is ignored for an element Blazor inserts after load, so the search box is focused explicitly
        // each time the palette opens; otherwise the first keystrokes go to the canvas instead of the query.
        // Its keys never reach the Designer root (stopPropagation on the input): the Escape that closes the palette
        // would otherwise also clear the selection or leave the preview.
        if (!Visible)
        {
            _focusPending = true;
            _session++;
            _query = string.Empty;
            _index = 0;
            _properties = [];
            _scrollTo = null;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Visible && _focusPending)
        {
            _focusPending = false;
            var session = _session;
            await _input.FocusAsync();
            if (LoadProperties is not null)
            {
                var properties = await LoadProperties();
                if (session == _session && Visible)
                {
                    _properties = properties;
                    StateHasChanged();
                }
            }
        }
        if (Visible && _scrollTo is { } id)
        {
            _scrollTo = null;
            await Js.InvokeVoidAsync("omniDesigner.scrollPaletteOption", _list, id);
        }
    }

    private void UpdateQuery(ChangeEventArgs e)
    {
        _query = e.Value?.ToString() ?? string.Empty;
        _index = 0;
    }

    private IReadOnlyList<DesignerCommand> Filter()
    {
        if (string.IsNullOrWhiteSpace(_query))
        {
            return PropertiesOnly ? _properties : Commands;
        }
        var terms = _query.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var candidates = PropertiesOnly ? _properties : Commands.Concat(_properties);
        return candidates.Where(c => terms.All(term =>
            c.Title.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
            T(c.Menu).Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
            (c.Id.StartsWith(PropertySearchCatalog.Prefix, StringComparison.Ordinal) &&
             c.Id[PropertySearchCatalog.Prefix.Length..].Contains(term, StringComparison.OrdinalIgnoreCase)))).ToList();
    }

    private Task Execute(DesignerCommand cmd)
    {
        _query = string.Empty;
        _index = 0;
        return OnExecute.InvokeAsync(cmd.Id);
    }

    private Task OnCloseClicked() => OnClose.InvokeAsync();

    private async Task HandleKey(KeyboardEventArgs e)
    {
        if (e.Key == "Escape") { await OnClose.InvokeAsync(); return; }
        if (e.Key is not ("ArrowDown" or "ArrowUp" or "Enter")) return;
        var items = Filter();
        if (items.Count == 0)
        {
            return;
        }
        _index = Math.Min(_index, items.Count - 1);
        if (e.Key == "ArrowDown")
        {
            _index = Math.Min(items.Count - 1, _index + 1);
        }
        else if (e.Key == "ArrowUp")
        {
            _index = Math.Max(0, _index - 1);
        }
        else
        {
            await Execute(items[_index]);
            return;
        }
        _scrollTo = OptionId(items[_index]);
    }
}
