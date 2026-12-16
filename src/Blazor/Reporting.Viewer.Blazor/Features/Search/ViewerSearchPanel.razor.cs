using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

public partial class ViewerSearchPanel
{
    private const int Size = 50;
    [CascadingParameter] internal ViewerSearchState State { get; set; } = default!;
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Parameter] public IReadOnlyList<ReportSection>? Sections { get; set; }
    [Parameter] public int SelectedSection { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public bool ThumbnailsEnabled { get; set; }
    [Parameter] public EventCallback OpenPages { get; set; }
    [Parameter] public bool SearchEnabled { get; set; }
    [Parameter] public EventCallback OpenSearch { get; set; }
    [Parameter] public EventCallback OpenMap { get; set; }
    [Parameter] public EventCallback<int> Navigate { get; set; }
    [Parameter] public int PageCount { get; set; }
    [Parameter] public EventCallback Close { get; set; }
    [Parameter] public EventCallback Return { get; set; }
    [Parameter] public EventCallback Changed { get; set; }
    [Parameter] public EventCallback<bool> Run { get; set; }
    [Parameter] public EventCallback<int> Select { get; set; }

    private ViewerText _text = default!;
    protected override void OnInitialized() => _text = new ViewerText(Services);
    private string T(string key, params object[] args) => _text.Get(key, args);
    private int First => Math.Max(0, State.Index) / Size * Size;

    private string Summary => State.Running
        ? T("{0} found · {1}/{2} pages", State.Offset + State.Matches.Count, State.Scanned, PageCount)
        : State.Matches.Count == 0 ? State.Failed || State.Incomplete ? "" : T("No matches")
        : State.Index < 0 ? T("{0} matches", State.Matches.Count)
        : T(State.More ? "{0} of {1}+" : "{0} of {1}", State.Offset + State.Index + 1, State.Offset + State.Matches.Count);

    private Task ChangeQuery(ChangeEventArgs e) => Change(e.Value?.ToString() ?? "", State.MatchCase, State.WholeWord);
    private Task ChangeCase(ChangeEventArgs e) => Change(State.Query, e.Value is true, State.WholeWord);
    private Task ChangeWord(ChangeEventArgs e) => Change(State.Query, State.MatchCase, e.Value is true);
    private Task Change(string query, bool matchCase, bool wholeWord)
    {
        State.Change(query, matchCase, wholeWord);
        return Changed.InvokeAsync();
    }

    private Task RunOrCancel()
    {
        if (!State.Running) return Run.InvokeAsync(false);
        State.Cancel();
        return Changed.InvokeAsync();
    }

    private Task OnKey(KeyboardEventArgs e)
    {
        if (e.Key != "Enter" || string.IsNullOrWhiteSpace(State.Query)) return Task.CompletedTask;
        if (State.Matches.Count > 0) return Step(e.ShiftKey ? -1 : 1);
        return State.Running ? Task.CompletedTask : Run.InvokeAsync(false);
    }

    private Task Step(int direction)
    {
        int count = State.Matches.Count;
        if (count == 0) return Task.CompletedTask;
        int index = State.Index < 0 ? (direction < 0 ? count - 1 : 0) : (State.Index + direction + count) % count;
        return Select.InvokeAsync(index);
    }
}
