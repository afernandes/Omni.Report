using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Components;

public partial class OutlineTree
{
    [Inject] private IJSRuntime Js { get; set; } = default!;
    private ElementReference _root;
    private ElementReference _renameField;
    private readonly HashSet<object> _collapsed = [];
    private ElementViewModel? _editing, _lastSelection, _dragging;
    private string _query = string.Empty;
    private string _name = string.Empty;
    private string? _issue;
    private string? _scrollTo;
    private bool _focusRename;
    private string? _focusRow;

    private static string Summary(ElementViewModel item) =>
        !string.IsNullOrWhiteSpace(item.Expression) ? item.Expression : item.Text ?? string.Empty;

    private bool Matches(ElementViewModel item) =>
        string.IsNullOrWhiteSpace(_query) || $"{item.Name} {T(item.KindLabel)} {Summary(item)}"
            .Contains(_query.Trim(), StringComparison.CurrentCultureIgnoreCase) || item.Children.Any(Matches);

    private bool MatchesBand(BandViewModel band) => string.IsNullOrWhiteSpace(_query)
        || GetBandLabel(band).Contains(_query.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private bool Expanded(object node) => !string.IsNullOrWhiteSpace(_query) || !_collapsed.Contains(node);

    private void Toggle(object node)
    {
        if (!_collapsed.Remove(node)) _collapsed.Add(node);
    }

    private IEnumerable<(ElementViewModel Item, int Depth)> Descendants(IEnumerable<ElementViewModel> items,
        bool showAll, int depth = 1)
    {
        foreach (var item in items)
        {
            if (!showAll && !Matches(item)) continue;
            yield return (item, depth);
            if (Expanded(item))
            {
                foreach (var child in Descendants(item.Children, showAll, depth + 1)) yield return child;
            }
        }
    }

    private void RevealSelection()
    {
        if (_lastSelection == SelectedElement) return;
        _lastSelection = SelectedElement;
        _editing = null;
        _issue = null;
        if (SelectedElement is null) return;
        var parent = SelectedElement;
        while (parent.ParentElement is { } next)
        {
            parent = next;
            _collapsed.Remove(parent);
        }
        if (Report.Bands.FirstOrDefault(b => b.Elements.Contains(parent)) is { } band)
        {
            _collapsed.Remove(band);
            if (!MatchesBand(band) && !Matches(SelectedElement)) _query = string.Empty;
        }
        _scrollTo = SelectedElement.Id;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusRow is { } focusId)
        {
            _focusRow = null;
            await Js.InvokeVoidAsync("omniDesigner.stepOutline", _root, focusId, 0);
        }
        if (_focusRename)
        {
            _focusRename = false;
            await _renameField.FocusAsync();
        }
        if (_scrollTo is { } id)
        {
            _scrollTo = null;
            await Js.InvokeVoidAsync("omniDesigner.revealOutline", _root, id);
        }
    }

    private void StartRename(ElementViewModel item)
    {
        if (SelectionCommands.IsProtected(item)) return;
        _editing = item;
        _name = item.Name ?? string.Empty;
        _focusRename = true;
        _issue = null;
    }

    private void RenameKey(KeyboardEventArgs key)
    {
        if (key.Key == "Escape") CancelRename();
        if (key.Key == "Enter") CommitRename();
    }

    private void CancelRename()
    {
        _focusRow = _editing?.Id;
        _editing = null;
        _issue = null;
    }

    private void CommitRename()
    {
        if (_editing is not { } item || SelectionCommands.IsProtected(item)) return;
        var value = _name.Trim();
        if (value.Length == 0 || value.Any(char.IsControl) || Report.AllElements().Any(other =>
            other != item && string.Equals(other.Name, value, StringComparison.OrdinalIgnoreCase)))
        {
            _issue = T("Enter a unique, non-empty component name.");
            _focusRename = true;
            return;
        }
        if (value != item.Name)
        {
            if (RenameComponent.Create(Report, item, value) is not { } rename)
            {
                _issue = T("Check the component name and locked references.");
                _focusRename = true;
                return;
            }
            Execute(rename);
        }
        CancelRename();
    }

    private async Task RowKeyAsync(KeyboardEventArgs key, BandViewModel band, ElementViewModel item)
    {
        if ((key.CtrlKey || key.MetaKey) && History is not null)
        {
            if (key.Key is "z" or "Z") History.Undo();
            if (key.Key is "y" or "Y") History.Redo();
            return;
        }
        if (key.Key == "F2") StartRename(item);
        if (key.Key == "Delete" && !SelectionCommands.IsProtected(item)) await RemoveElementAsync(band, item);
        if (key.Key == "ArrowLeft") _collapsed.Add(item);
        if (key.Key == "ArrowRight") _collapsed.Remove(item);
        if (key.Key is not ("ArrowDown" or "ArrowUp")) return;
        var step = key.Key == "ArrowUp" ? -1 : 1;
        if (!key.AltKey)
        {
            await Js.InvokeVoidAsync("omniDesigner.stepOutline", _root, item.Id, step);
            return;
        }
        if (key.ShiftKey)
        {
            var bands = Report.Bands.ToList();
            var index = bands.IndexOf(band) + step;
            if ((uint)index < bands.Count) await TransferAsync(item, bands[index], bands[index].Elements.Count);
        }
        else
        {
            await TransferAsync(item, band, (item.ParentElement?.Children ?? band.Elements).IndexOf(item) + step, item.ParentElement);
        }
    }

    private Task DropOnItemAsync(BandViewModel band, ElementViewModel target)
    {
        if (target.Kind == DesignerElementKind.Rectangle && target != _dragging)
            return TransferAsync(_dragging, band, target.Children.Count, target);
        var parent = target.ParentElement;
        return TransferAsync(_dragging, band, (parent?.Children ?? band.Elements).IndexOf(target), parent);
    }

    private async Task TransferAsync(ElementViewModel? item, BandViewModel band, int index, ElementViewModel? parent = null)
    {
        _dragging = null;
        if (item is null) return;
        if (Features.Groups.GroupCommands.Transfer(Report, item, band, parent, index) is not { } command)
        {
            _issue = T("This component cannot move to that position.");
            return;
        }
        _issue = null;
        Execute(command);
        _collapsed.Remove(band);
        await OnBandActivated.InvokeAsync(band);
        await OnSelect.InvokeAsync(item);
        _scrollTo = item.Id;
        _focusRow = item.Id;
    }
}
