using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Reporting.Layout;
using Reporting.Paper;

namespace Reporting.Viewer.Blazor;

public partial class PageFormOutputDialog
{
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Parameter, EditorRequired] public RenderedPage Page { get; set; } = default!;
    [Parameter] public bool Printing { get; set; }
    [Parameter] public PaperMode InitialMode { get; set; }
    [Parameter] public EventCallback<PaperMode> OnApply { get; set; }
    [Parameter] public EventCallback OnCancel { get; set; }

    private ElementReference _dialog;
    private ViewerText _text = default!;
    private PaperMode _mode;
    private string? _preview;
    private readonly string _id = $"paper-{Guid.NewGuid():N}";

    protected override void OnInitialized()
    {
        _text = new ViewerText(Services);
        Select(InitialMode);
    }

    private void Select(PaperMode mode)
    {
        _mode = mode;
        _preview = Convert.ToBase64String(PageFormPreview.Render(Page, Printing, mode));
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender) await Js.InvokeVoidAsync("omniViewer.openExportDialog", _dialog);
    }
}
