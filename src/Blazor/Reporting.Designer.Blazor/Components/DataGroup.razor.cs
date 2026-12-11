using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.Components;

public partial class DataGroup
{
    [Parameter] public string Title { get; set; } = "";
    [Parameter] public string AddLabel { get; set; } = "";
    [Parameter] public int Count { get; set; }
    [Parameter] public bool Expanded { get; set; }
    [Parameter] public EventCallback<bool> ExpandedChanged { get; set; }
    [Parameter] public EventCallback OnAdd { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private ElementReference _toggle;
    public ValueTask FocusAsync() => _toggle.FocusAsync();
}
