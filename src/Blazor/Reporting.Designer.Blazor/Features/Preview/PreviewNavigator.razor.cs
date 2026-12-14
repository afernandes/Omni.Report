using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Services;
using Reporting.Layout;
using Reporting.Layout.Primitives;

namespace Reporting.Designer.Blazor.Components;

public partial class PreviewNavigator
{
    [Parameter, EditorRequired] public PreparedReport Document { get; set; } = default!;
    [Parameter] public int Index { get; set; }
    [Parameter] public EventCallback<int> Navigate { get; set; }
    [Parameter] public EventCallback<string> Source { get; set; }

    private readonly Dictionary<int, string> _images = [];
    private readonly List<(string Id, string Label)> _items = [];
    private PreviewPageCache? _cache;
    private int _page = -1;
    private int _match = -1;
    private int _matchedPage = -1;
    private string _query = "";
    private string? _lastQuery;
    private string? _message;
    private int _generation;

    protected override void OnParametersSet()
    {
        if (_page == Index || Document.PageCount == 0) return;
        _page = Index;
        if (_matchedPage != Index) _match = -1;
        _items.Clear();
        foreach (var primitive in Document.GetPage(Index).Primitives)
        {
            if (primitive.SourceElementId is not { } id) continue;
            var text = primitive is DrawTextPrimitive line ? line.Text : primitive.GetType().Name;
            _items.Add((id, $"{_items.Count + 1} · {text[..Math.Min(text.Length, 90)]}"));
        }
        _cache ??= new PreviewPageCache(Document);
        _cache.SetScale(.15);
        foreach (var key in _images.Keys.Where(k => Math.Abs(k - Index) > 2).ToArray()) _images.Remove(key);
        for (var i = Math.Max(0, Index - 2); i < Math.Min(Document.PageCount, Index + 3); i++)
        {
            if (!_images.ContainsKey(i)) _images[i] = $"data:image/png;base64,{Convert.ToBase64String(_cache[i])}";
        }
    }

    private Task RevealAsync(ChangeEventArgs args) => args.Value?.ToString() is { Length: > 0 } id
        ? Source.InvokeAsync(id) : Task.CompletedTask;

    private async Task FindAsync()
    {
        var query = _query.Trim();
        if (query.Length == 0) return;
        var generation = ++_generation;
        var start = Index;
        var count = Document.PageCount;
        if (_lastQuery != query) _match = -1;
        _lastQuery = query;
        _message = T("Searching…");
        for (var offset = 0; offset <= count && count > 0; offset++)
        {
            if (offset % 5 == 0) await Task.Yield();
            if (generation != _generation || start != Index || Document.PageCount == 0) return;
            var index = (start + offset) % count;
            var page = Document.GetPage(index);
            for (int i = offset == 0 ? _match + 1 : 0; i < page.Primitives.Count; i++)
            {
                if (page.Primitives[i] is not DrawTextPrimitive text ||
                    !text.Text.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                {
                    continue;
                }
                _matchedPage = index;
                _match = i;
                await Navigate.InvokeAsync(index);
                _message = $"{index + 1} · {text.Text}";
                return;
            }
        }
        _message = T("No matches");
    }

    public void Dispose() => _generation++;
}
