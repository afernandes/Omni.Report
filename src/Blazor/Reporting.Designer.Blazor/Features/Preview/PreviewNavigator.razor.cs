using Microsoft.AspNetCore.Components;
using Reporting.Layout;
using Reporting.Layout.Primitives;

namespace Reporting.Designer.Blazor.Components;

public partial class PreviewNavigator
{
    [Parameter, EditorRequired] public PreparedReport Document { get; set; } = default!;
    [Parameter] public int Index { get; set; }
    [Parameter] public EventCallback<string> Source { get; set; }

    private readonly List<(string Id, string Label)> _items = [];
    private int _page = -1;
    private PreparedReport? _document;

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_document, Document))
        {
            _document = Document;
            _items.Clear();
            _page = -1;
        }
        if (_page == Index || Document.PageCount == 0) return;
        _page = Index;
        _items.Clear();
        foreach (var primitive in Document.GetPage(Index).Primitives)
        {
            if (primitive.SourceElementId is not { } id) continue;
            var text = primitive is DrawTextPrimitive line ? line.Text : primitive.GetType().Name;
            _items.Add((id, $"{_items.Count + 1} · {text[..Math.Min(text.Length, 90)]}"));
        }
    }

    private Task RevealAsync(ChangeEventArgs args) => args.Value?.ToString() is { Length: > 0 } id
        ? Source.InvokeAsync(id) : Task.CompletedTask;
}
