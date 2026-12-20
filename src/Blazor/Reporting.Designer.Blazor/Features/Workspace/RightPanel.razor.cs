using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Printing;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Designer.Blazor.PropertyEditing.Search;
using Reporting.Designer.Blazor.Services;
namespace Reporting.Designer.Blazor.Components;

public partial class RightPanel
{
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Parameter] public bool PaletteOpen { get; set; }
    [Parameter] public EventCallback OnSearchProperties { get; set; }
    private ElementReference _panel;
    private ElementReference _filterToggle;
    private string _filter = "all";
    private bool _alphabetical;
    private PropertyViewOptions ViewOptions => new(_filter, _alphabetical, Resources?.Favorites ?? _favorites,
        EventCallback.Factory.Create<string>(this, ToggleFavoriteAsync));

    private async Task ToggleFavoriteAsync(string path)
    {
        var favorites = Resources?.Favorites ?? _favorites;
        if (!favorites.Remove(path)) favorites.Add(path);
        else if (_filter == "favorites") await FocusFilterAsync();
        if (Resources is not null) await Resources.SaveFavoritesAsync();
    }

    [CascadingParameter] private Features.Formatting.DesignerResources? Resources { get; set; }
    private readonly HashSet<string> _favorites = new(StringComparer.Ordinal);
    [CascadingParameter] private CommandHistory? History { get; set; }

    private void Unlock()
    {
        var actions = Selection.Where(e => e.IsLocked)
            .Select(e => (IDesignerCommand)new ChangePropertyCommand<bool>("Unlock", () => e.IsLocked,
                value => e.IsLocked = value, false)).ToArray();
        if (actions.Length == 0) return;
        var action = new CompositeCommand("Unlock selection", actions);
        if (History is null) action.Execute();
        else History.Push(action);
    }
    private ValueTask FocusFilterAsync() => _filterToggle.FocusAsync(preventScroll: true);
    private string? _pathToReveal;

    internal async Task<IReadOnlyList<DesignerCommand>> GetPropertyCommandsAsync()
    {
        if (Selected is not { } selected || Selection.Count > 1) return [];
        var rows = await Js.InvokeAsync<PropertySearchRow[]?>("omniDesigner.propertyRows", _panel);
        return rows is null || Selected != selected ? [] :
            PropertySearchCatalog.Build(selected.ToElement().GetType(), rows, key => T(key));
    }

    internal void ShowOutline()
    {
        _tab = 1;
        StateHasChanged();
    }

    internal void ShowProperties(bool resetFilter = true)
    {
        _tab = 0;
        if (resetFilter) _filter = "all";
        StateHasChanged();
    }

    internal void RevealProperty(string path)
    {
        _tab = 0;
        _filter = "all";
        _pathToReveal = path;
        StateHasChanged();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_pathToReveal is not { } path) return;
        _pathToReveal = null;
        await Js.InvokeVoidAsync("omniDesigner.focusProperty", _panel, path);
        StateHasChanged();
    }

    [Parameter, EditorRequired] public ReportDefinitionViewModel Report { get; set; } = default!;
    [Parameter] public ElementViewModel? Selected { get; set; }
    [Parameter] public IReadOnlyList<ElementViewModel> Selection { get; set; } = Array.Empty<ElementViewModel>();
    [Parameter] public string BandLabel { get; set; } = "Detail";
    [Parameter] public EventCallback<ElementViewModel?> OnSelect { get; set; }
    /// <summary>Opens the expression editor for the selected matrix measure.</summary>
    [Parameter] public EventCallback<int> OnEditMeasure { get; set; }
    [Parameter] public EventCallback<string?> OnOpenExpressionEditor { get; set; }
    [Parameter] public BandViewModel? ActiveBand { get; set; }
    [Parameter] public EventCallback<BandViewModel> OnBandActivated { get; set; }
    [Parameter] public IReadOnlyList<DesignerDataSource> DataSources { get; set; } = Array.Empty<DesignerDataSource>();
    [Parameter] public IReadOnlyList<DesignerParameter> Parameters { get; set; } = Array.Empty<DesignerParameter>();
    /// <summary>Master-detail relations, forwarded to the OutlineTree's per-SubDetail
    /// DataMember picker.</summary>
    [Parameter] public System.Collections.ObjectModel.ObservableCollection<DesignerRelation>? Relations { get; set; }

    [Parameter] public string? FieldDataSet { get; set; }

    private string? SelectedDetailDataSet
    {
        get
        {
            var root = Selected?.CellOwner ?? Selected;
            while (root?.ParentElement is not null) root = root.ParentElement;
            var detail = Report.FindBand(DesignerBandKind.Detail);
            return root is not null && detail?.Elements.Contains(root) == true ? detail.DataSetName : null;
        }
    }

    private IEnumerable<ElementViewModel> OutsideElements()
    {
        foreach (var band in Report.Bands)
        {
            if (BandDesignArea.For(Report.PageSetup, band) is not { } area) continue;
            foreach (var outside in FindOutside(band.Elements, area))
            {
                yield return outside;
            }
        }
    }

    private static IEnumerable<ElementViewModel> FindOutside(IEnumerable<ElementViewModel> elements, BandDesignArea area)
    {
        foreach (var element in elements)
        {
            if (!area.Contains(element.Bounds)) yield return element;
            if (element.Children.Count == 0) continue;
            foreach (var outside in FindOutside(element.Children, area.Inside(element)))
            {
                yield return outside;
            }
        }
    }

    private int _tab;

    // Captures the selected element's current style as a reusable report-level named style.
    private void HandleCreateNamedStyle(string name)
    {
        if (Selected is not null)
        {
            var draft = new Reporting.Layout.ReportStyleEditor(Report.Build()).Set(name, Selected.LocalStyle);
            var command = Report.StyleCommand(draft.Definition);
            if (History is null)
            {
                command.Execute();
            }
            else
            {
                History.Push(command);
            }
        }
    }
}
