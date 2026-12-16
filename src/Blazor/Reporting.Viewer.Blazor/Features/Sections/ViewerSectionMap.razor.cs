using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

public partial class ViewerSectionMap
{
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyList<ReportSection> Sections { get; set; } = [];
    [Parameter, EditorRequired] public HashSet<int> Collapsed { get; set; } = default!;
    [Parameter] public int Selected { get; set; }
    [Parameter] public EventCallback<int> Navigate { get; set; }

    private ViewerText _text = default!;
    private ElementReference _map;
    private IReadOnlyList<ReportSection>? _source;
    private readonly HashSet<int> _branches = [];
    private int[] _parents = [];
    private int[] _levels = [];
    private int _previous = -2;
    private bool _scroll;

    protected override void OnInitialized() => _text = new ViewerText(Services);
    private string T(string key, params object[] args) => _text.Get(key, args);

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_source, Sections))
        {
            _source = Sections;
            _previous = -2;
            _branches.Clear();
            _parents = new int[Sections.Count];
            _levels = new int[Sections.Count];
            var seen = new Dictionary<int, int>();
            for (int i = 0; i < Sections.Count; i++)
            {
                var section = Sections[i];
                _parents[i] = -1;
                if (section.ParentOccurrenceId is int key && seen.TryGetValue(key, out int parent))
                {
                    _parents[i] = parent;
                    _levels[i] = _levels[parent] + 1;
                    _branches.Add(parent);
                }
                if (section.OccurrenceId is int id) seen.TryAdd(id, i);
            }
        }
        if (_previous == Selected) return;
        _previous = Selected;
        if ((uint)Selected >= _parents.Length) return;
        for (int parent = _parents[Selected]; parent >= 0; parent = _parents[parent])
            Collapsed.Remove(parent);
        _scroll = true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_scroll) return;
        _scroll = false;
        try
        {
            await Js.InvokeVoidAsync("omniViewer.revealSection", _map);
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { /* Native navigation remains available without the host script. */ }
    }

    private IEnumerable<int> VisibleSections()
    {
        var hidden = new HashSet<int>();
        for (int i = 0; i < Sections.Count; i++)
        {
            int parent = _parents[i];
            if (parent >= 0 && (Collapsed.Contains(parent) || hidden.Contains(parent)))
                hidden.Add(i);
            else
                yield return i;
        }
    }

    private void Toggle(int index)
    {
        if (!Collapsed.Add(index)) Collapsed.Remove(index);
    }
}
