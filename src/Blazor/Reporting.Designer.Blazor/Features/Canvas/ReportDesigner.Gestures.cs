using Microsoft.JSInterop;
using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Features.Creation;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    // ─── JS interop callbacks ───────────────────────────────────────────────────
    /// <summary>Called from <c>omniDesigner</c> when keyboard focus enters or leaves a text field inside the
    /// Designer, so <c>OnKeyDown</c> leaves the field's keys (Backspace, arrows, Ctrl+Z…) to the field.</summary>
    [JSInvokable]
    public void OnTextFieldFocusChanged(bool inTextField) => _focusInTextField = inTextField;

    /// <summary>Commits a move or resize using the original public contract.</summary>
    public Task OnGestureCommit(GesturePayload payload) => TryCommitGestureAsync(payload);

    /// <summary>Returns whether the gesture was applied so the browser can revert a rejected edit.</summary>
    [JSInvokable(nameof(OnGestureCommit))]
    public Task<bool> TryCommitGestureAsync(GesturePayload payload)
    {
        if (State.IsPreviewing || payload.Kind is not ("move" or "resize")) return Task.FromResult(false);
        var changes = new List<IDesignerCommand>();
        var heights = new Dictionary<BandViewModel, Unit>();
        var ids = new HashSet<string>();
        foreach (var gesture in payload.Siblings.Prepend(payload))
        {
            var element = State.EditableItems.FirstOrDefault(e => e.Id == gesture.ElementId);
            var band = element is null ? null : Features.Groups.GroupEdit.Band(State.Report, element);
            if (band?.Kind.ToString() != gesture.BandKind) return Task.FromResult(false);
            if (band is null || element is null || !ids.Add(element.Id) || SelectionCommands.IsProtected(element)
                || SelectionEdit.IsBound(element, "Bounds"))
            {
                return Task.FromResult(false);
            }

            var area = BandDesignArea.For(State.Report, element);
            var resize = gesture == payload && payload.Kind == "resize";
            var proposed = new Rectangle(Unit.FromMm(gesture.XMm), Unit.FromMm(gesture.YMm),
                resize ? Unit.FromMm(gesture.WidthMm) : element.Width,
                resize ? Unit.FromMm(gesture.HeightMm) : element.Height);
            if (payload.DestinationId is { } targetId)
            {
                var target = State.EditableItems.FirstOrDefault(e => e.Id == targetId);
                if (resize || payload.Siblings.Length != 0 || target is null ||
                    Features.Groups.GroupCommands.Transfer(State.Report, element, band, target,
                        target.Children.Count, proposed) is not { } transfer)
                {
                    return Task.FromResult(false);
                }
                State.History.Push(transfer);
                State.EnterGroup(target);
                State.SelectedElement = element;
                return Task.FromResult(true);
            }
            var bounds = area?.Fit(proposed) ?? proposed;
            if (bounds.X != element.X || bounds.Y != element.Y)
                changes.Add(new MoveElementCommand(element, bounds.X, bounds.Y));
            if (resize && (bounds.Width != element.Width || bounds.Height != element.Height))
                changes.Add(new ResizeElementCommand(element, bounds.Width, bounds.Height));

            var bottom = bounds.Y + bounds.Height;
            if (area is null && bottom > heights.GetValueOrDefault(band, band.Height)
                && !band.PropertyExpressions.ContainsKey("Height"))
            {
                heights[band] = bottom;
            }
        }
        foreach (var (band, height) in heights)
            changes.Add(new ChangePropertyCommand<Unit>("Grow band", () => band.Height, value => band.Height = value, height));
        if (changes.Count == 0) return Task.FromResult(false);
        State.History.Push(new CompositeCommand(payload.Kind == "move" ? "Move element" : "Resize element", changes));
        return Task.FromResult(true);
    }

    /// <summary>Called from <c>omniDesigner</c> when a field is dropped from the data tree.</summary>
    [JSInvokable]
    public Task OnFieldDrop(FieldDropPayload payload)
    {
        var band = State.Report.Bands.FirstOrDefault(b => b.Kind.ToString() == payload.BandKind);
        if (band is null)
        {
            return Task.CompletedTask;
        }
        if (DropOutsideCell(band, payload.XMm, payload.YMm)) return Task.CompletedTask;
        var element = new ElementViewModel(DesignerElementKind.TextBox, Guid.NewGuid().ToString("n"))
        {
            X = Unit.FromMm(payload.XMm),
            Y = Unit.FromMm(payload.YMm),
            Width = Unit.FromMm(50),
            Height = Unit.FromMm(6),
            Name = payload.FieldName.Replace('.', '_'),
            Expression = "{Fields." + payload.FieldName + "}",
        };
        InsertElement(band, element, activateBand: true);
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> when a band resize handle commits.</summary>
    [JSInvokable]
    public Task OnBandResize(BandResizePayload payload)
    {
        var band = State.Report.Bands.FirstOrDefault(b => b.Kind.ToString() == payload.BandKind);
        if (band is null)
        {
            return Task.CompletedTask;
        }
        if (band.Kind == DesignerBandKind.Detail && State.Report.PageSetup.Labels is not null)
        {
            return Task.CompletedTask;
        }
        // Floor: never shrink below the bottom edge of the lowest element in this band.
        // Crystal Reports / SSRS / DevExpress all clamp the band-resize handle here — going
        // below would leave elements visually overflowing into the next band.
        double elementsFloorMm = 0;
        foreach (var el in band.Elements)
        {
            var bottom = el.Y.ToMm() + el.Height.ToMm();
            if (bottom > elementsFloorMm)
            {
                elementsFloorMm = bottom;
            }
        }
        var minH = Math.Max(2, elementsFloorMm);
        var newH = Unit.FromMm(Math.Max(minH, payload.HeightMm));
        if (!State.IsPreviewing && newH != band.Height && !band.PropertyExpressions.ContainsKey("Height"))
        {
            State.History.Push(new ChangePropertyCommand<Unit>("Resize band", () => band.Height, h => band.Height = h, newH));
        }
        return Task.CompletedTask;
    }

    private bool DropOutsideCell(BandViewModel band, double x, double y)
    {
        if (State.EditingGroup is not null && band != State.ActiveBand) return true;
        var area = State.EditingGroup is { } group
            ? BandDesignArea.Local(group)
            : BandDesignArea.For(State.Report.PageSetup, band);
        return area is not null && (x < 0 || y < 0 || x >= area.Width.ToMm() || y >= area.Height.ToMm());
    }

    // A zoom change re-rasterizes the preview at the new density: a 96-DPI image enlarged to 200% blurs.
    private void OnPreviewZoomChanged(int zoom) => _preview.SetZoom(zoom);

    /// <summary>Called from <c>omniDesigner</c> when the user wheel-scrolls with Ctrl
    /// held inside the canvas. Routes to the active surface — design canvas adjusts
    /// <c>State.Zoom</c> (0.25–4.0); preview mode adjusts <c>_preview.Zoom</c> (25–400%).
    /// Both ranges intentionally mirror their corresponding toolbar buttons.</summary>
    [JSInvokable]
    public Task OnZoomDelta(double delta)
    {
        if (State.IsPreviewing)
        {
            return _canvasRegion?.ZoomByAsync((int)Math.Round(delta * 100)) ?? Task.CompletedTask;
        }
        else
        {
            SetZoom(State.Zoom + delta);
        }
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> when the marquee finishes — receives the ids
    /// of all elements caught under the rectangle.</summary>
    [JSInvokable]
    public Task OnMarqueeSelect(string[] elementIds)
    {
        var all = State.EditableItems.ToDictionary(e => e.Id);
        var picked = elementIds.Where(all.ContainsKey).Select(id => all[id]).ToList();
        if (picked.Count == 0)
        {
            State.ClearSelection();
        }
        else
        {
            State.SelectMany(picked);
        }
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> on Shift+click to toggle multi-selection.</summary>
    [JSInvokable]
    public Task OnShiftClickElement(string elementId)
    {
        var el = State.EditableItems.FirstOrDefault(e => e.Id == elementId);
        if (el is not null)
        {
            State.ToggleSelection(el);
        }
        return Task.CompletedTask;
    }

    /// <summary>Called from <c>omniDesigner</c> when a toolbox item is dropped on a band.</summary>
    [JSInvokable]
    public Task OnToolboxDrop(DropPayload payload)
    {
        var component = State.Components.Find(payload.Kind);
        var kind = DesignerElementKind.External;
        if (component is null && (!Enum.TryParse(payload.Kind, out kind) || !Enum.IsDefined(kind) || kind == DesignerElementKind.External))
        {
            return Task.CompletedTask;
        }
        var band = State.Report.Bands.FirstOrDefault(b => b.Kind.ToString() == payload.BandKind);
        if (band is null)
        {
            return Task.CompletedTask;
        }
        if (DropOutsideCell(band, payload.XMm, payload.YMm)) return Task.CompletedTask;
        var x = Unit.FromMm(payload.XMm);
        var y = Unit.FromMm(payload.YMm);
        var element = component is null ? NewElement(kind, x, y) : DesignerElementFactory.Create(component, x, y);
        InsertElement(band, element, activateBand: true);
        return Task.CompletedTask;
    }
}
