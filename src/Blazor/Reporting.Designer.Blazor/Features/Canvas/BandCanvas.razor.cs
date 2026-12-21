using Reporting.Designer.Blazor.Features.Formatting.Colors;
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
using System.Globalization;
namespace Reporting.Designer.Blazor.Components;

public partial class BandCanvas
{
    [CascadingParameter(Name = "ExpressionDiagnostic")]
    private Func<ElementViewModel, string?>? ExpressionDiagnostic { get; set; }

    [CascadingParameter] internal Features.Tablix.TablixSelection? Grid { get; set; }
    [Parameter, EditorRequired] public ReportDefinitionViewModel Report { get; set; } = default!;
    [Parameter] public ElementViewModel? SelectedElement { get; set; }
    [Parameter] public EventCallback<ElementViewModel?> SelectedElementChanged { get; set; }
    [Parameter] public BandViewModel? ActiveBand { get; set; }
    [Parameter] public EventCallback<BandViewModel?> ActiveBandChanged { get; set; }
    [Parameter] public DotNetObjectReference<object>? InteropRef { get; set; }
    [Parameter] public bool GridVisible { get; set; }
    [Parameter] public IReadOnlyList<DesignerDataSource> DataSources { get; set; } = Array.Empty<DesignerDataSource>();
    [Parameter] public IReadOnlyList<DesignerParameter> Parameters { get; set; } = Array.Empty<DesignerParameter>();
    /// <summary>Master-detail relations from the catalog. Passed straight through to the
    /// SubDetail band's DataMember picker so the user picks from a list rather than typing
    /// the relation name from memory.</summary>
    [Parameter] public System.Collections.ObjectModel.ObservableCollection<DesignerRelation>? Relations { get; set; }

    private string BandStripTitle(BandViewModel band)
    {
        var baseTitle = T("{0} band — click to focus", GetBandLabel(band));
        if (!string.IsNullOrEmpty(band.GroupExpression))
        {
            return baseTitle + "\n" + T("Grouped by: {0}", band.GroupExpression);
        }
        return baseTitle;
    }

    /// <summary>Tooltip for the SubDetail's DataMember select — resolves the chosen
    /// identifier against the catalog and explains what the band will iterate.</summary>
    private string DataMemberTitle(BandViewModel band)
    {
        if (string.IsNullOrEmpty(band.DataMember))
        {
            return T("Select a master-detail relation or a data source.");
        }
        var rel = Relations?.FirstOrDefault(r => r.Name == band.DataMember);
        if (rel is not null)
        {
            return T("Relation '{0}': filter {1} where {2} matches the current {3}.{4}.",
                rel.Name, rel.ChildSource, rel.ChildField, rel.ParentSource, rel.ParentField);
        }
        if (DataSources.Any(d => d.Name == band.DataMember))
        {
            return T("Source '{0}': repeat for every row (no parent filter).", band.DataMember);
        }
        return T("⚠ {0} was not found. Check whether it was renamed or removed.", band.DataMember);
    }

    /// <summary>Returns the inline expression error for <paramref name="el"/> or null when
    /// the expression is valid / the element doesn't carry one. Computed on every render —
    /// the underlying regex/walker is cheap (typical .repx has &lt;50 elements with
    /// expressions) and avoids the cache-invalidation complexity of persisting it on the VM.</summary>
    private string? GetExpressionError(ElementViewModel el)
    {
        if (ExpressionDiagnostic is not null) return ExpressionDiagnostic(el);
        if (string.IsNullOrEmpty(el.Expression))
        {
            return null;
        }
        return ExpressionValidator.Validate(el.Expression, DataSources, Parameters, T);
    }

    /// <summary>Pixels per mm — chosen so that A4 (210mm) prints at the canonical 720px.</summary>
    private const double PxPerMm = 720.0 / 210.0; // ≈ 3.4286

    private readonly Dictionary<ElementViewModel, ElementReference> _pendingElements = new();
    private readonly Dictionary<BandViewModel, ElementReference> _pendingBandHandles = new();
    private ElementReference _pageRef;
    private bool _pageMarqueeAttached;

    [CascadingParameter] private CommandHistory? History { get; set; }
    [Parameter] public EventCallback<string> EditExpression { get; set; }

    private bool _focusInline;
    private ElementViewModel? _inlineEditElement;
    private string _inlineEditValue = string.Empty;
    private ElementReference _inlineEditorRef;

    private double PageWidthMm => Report.PageSetup.PageWidth.ToMm();
    private double MarginTopMm => Report.PageSetup.Margins.Top.ToMm();
    private double MarginLeftMm => Report.PageSetup.Margins.Left.ToMm();
    private double MarginRightMm => Report.PageSetup.Margins.Right.ToMm();
    private double MarginBottomMm => Report.PageSetup.Margins.Bottom.ToMm();

    private string? GetColumnGuideStyle()
    {
        var setup = Report.PageSetup;
        if (setup.IsContinuous || setup.Columns <= 1)
        {
            return null;
        }

        var column = setup.GetColumnWidth();
        var pitch = column + setup.ColumnSpacing;
        return $"left:{PxStr(column.ToMm())}px;width:{PxStr(pitch.ToMm() * (setup.Columns - 1))}px;"
            + $"--column-pitch:{PxStr(pitch.ToMm())}px;--column-gap:{PxStr(setup.ColumnSpacing.ToMm())}px;";
    }

    /// <summary>Always-invariant px-string. Critical: server-side Blazor in pt-BR would otherwise
    /// format <c>154.35</c> as <c>"154,35px"</c> — CSS invalid — and every band would collapse
    /// to height 0, stacking every element on the same Y.</summary>
    [CascadingParameter] private Features.Formatting.DesignerResources? Resources { get; set; }
    private Reporting.Styling.ReportPalette? Palette => Resources?.Palette;

    private string BandContentStyle(BandViewModel band, BandDesignArea? area)
    {
        var size = area is null ? string.Empty : $"width:{PxStr(area.Width.ToMm())}px;height:{PxStr(area.Height.ToMm())}px;";
        return band.BackgroundColor is { } color
            ? $"{size}background-color:{ColorCssConverter.Css(color.Resolve(Palette))};"
            : size;
    }

    private static string PxStr(double mm)
        => (mm * PxPerMm).ToString("F2", CultureInfo.InvariantCulture);

    /// <summary>Returns the band-strip's negative-left offset in pixels: enough to clear
    /// the band's left edge (38 px gutter width, matching --band-strip-w) plus the page's
    /// left margin (converted from mm to px). The strip's right edge then lands EXACTLY
    /// at the page's outer left edge — band labels live in the canvas gutter, never on
    /// top of the paper. Returns a positive number (the caller prefixes the minus sign).</summary>
    private string StripLeftOffsetPx()
    {
        const double StripWidthPx = 38;
        var marginPx = MarginLeftMm * PxPerMm;
        return (StripWidthPx + marginPx).ToString("F2", CultureInfo.InvariantCulture);
    }

    private static string FormatMm(double mm)
        => mm.ToString("F0", CultureInfo.InvariantCulture) + "mm";

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // A keyed handle is captured only when its DOM node is created. Drain the
        // queue before awaiting interop so a later render can capture new nodes.
        var handles = _pendingBandHandles.ToArray();
        _pendingBandHandles.Clear();
        // Lock changes replace the keyed element so the new listener gets its current options.
        var elements = _pendingElements.ToArray();
        _pendingElements.Clear();

        // Page-level marquee for multi-selection — wire once.
        if (firstRender && !_pageMarqueeAttached)
        {
            _pageMarqueeAttached = true;
            try { await Js.InvokeVoidAsync("omniDesigner.attachPageMarquee", _pageRef); }
            catch (JSDisconnectedException) { return; }
            catch (JSException) { }
            catch (InvalidOperationException) { }
        }

        foreach (var (band, handle) in handles)
        {
            try
            {
                await Js.InvokeVoidAsync("omniDesigner.attachBandResize", handle, band.Kind.ToString());
            }
            catch (JSDisconnectedException) { return; }
            catch (JSException) { }
            catch (InvalidOperationException) { }
        }

        foreach (var (element, reference) in elements)
        {
            try
            {
                await Js.InvokeVoidAsync("omniDesigner.attachElement", reference,
                    new { snap = true, snapMm = 1, locked = element.IsLocked });
            }
            catch (JSDisconnectedException) { return; }
            catch (JSException) { }
            catch (InvalidOperationException) { }
        }

        // Focus inline editor if it just opened.
        if (_focusInline && _inlineEditElement is not null)
        {
            _focusInline = false;
            try { await Js.InvokeVoidAsync("omniDesigner.focusInline", _inlineEditorRef); }
            catch (JSDisconnectedException) { }
            catch (JSException) { await _inlineEditorRef.FocusAsync(preventScroll: true); }
            catch (InvalidOperationException) { }
        }
    }

    private Task ClearSelection()
    {
        if (_inlineEditElement is not null)
        {
            return CommitInlineEdit();
        }
        return SelectedElementChanged.InvokeAsync(null);
    }

    private async Task OnBandClicked(BandViewModel band, MouseEventArgs e)
    {
        // Click on the band content (empty area between elements): focus that band so the
        // next paste / Insert-menu / toolbox-click lands here. Element selection is left
        // alone — Figma / DevExpress / Telerik all keep the current multi-selection when
        // the user clicks an empty band area. To clear selection, click outside the page
        // or press Escape.
        await ActiveBandChanged.InvokeAsync(band);
    }

    private Task OnBandStripClicked(BandViewModel band)
        => ActiveBandChanged.InvokeAsync(band);

    private Task OnElementClicked(ElementViewModel element, MouseEventArgs e)
    {
        // The pointer handler has already toggled the item in the selection.
        if (e.ShiftKey || e.CtrlKey || e.MetaKey)
        {
            return Task.CompletedTask;
        }
        return SelectedElementChanged.InvokeAsync(element);
    }

    [Parameter] public EventCallback<ElementViewModel> OnEditComponent { get; set; }

    [CascadingParameter] private DesignerState? Session { get; set; }

    private static string FrameStyle(ElementViewModel item)
    {
        var frame = Features.Groups.GroupEdit.Frame(item);
        var box = frame.Bounds;
        var local = frame.LocalBounds;
        var left = box.X.ToMm() + (box.Width.ToMm() - local.Width.ToMm()) / 2;
        var top = box.Y.ToMm() + (box.Height.ToMm() - local.Height.ToMm()) / 2;
        return $"left:{PxStr(left)}px;top:{PxStr(top)}px;width:{PxStr(local.Width.ToMm())}px;" +
            $"height:{PxStr(local.Height.ToMm())}px;transform:rotate({frame.Angle}deg);";
    }

    private Task OnElementDoubleClicked(ElementViewModel element)
    {
        if (Session is not null && Features.Groups.GroupEdit.CanEnter(element))
        {
            Session.EnterGroup(element);
            return Task.CompletedTask;
        }
        if (OnEditComponent.HasDelegate) return OnEditComponent.InvokeAsync(element);
        BeginInlineEdit(element);
        return Task.CompletedTask;
    }

    internal void BeginInlineEdit(ElementViewModel element)
    {
        // Only Label and TextBox support inline edit (their content is editable).
        if (element.Kind != DesignerElementKind.Label && element.Kind != DesignerElementKind.TextBox)
        {
            return;
        }
        if (element.IsLocked)
        {
            return;
        }
        _focusInline = true;
        _inlineEditElement = element;
        _inlineEditValue = element.Kind == DesignerElementKind.Label
            ? element.Text
            : element.Expression;
        StateHasChanged();
    }

    private Task OpenInlineExpression()
    {
        if (_inlineEditElement is null) return Task.CompletedTask;
        _inlineEditElement = null;
        return EditExpression.InvokeAsync(_inlineEditValue);
    }

    private Task CommitInlineEdit()
    {
        var element = _inlineEditElement;
        _inlineEditElement = null;
        if (element is null || element.IsLocked) return Task.CompletedTask;

        bool label = element.Kind == DesignerElementKind.Label;
        string Read() => label ? element.Text : element.Expression;
        void Write(string value)
        {
            if (label) element.Text = value;
            else element.Expression = value;
        }

        if (Read() != _inlineEditValue)
        {
            var change = new ChangePropertyCommand<string>(label ? "Edit text" : "Edit expression",
                Read, Write, _inlineEditValue);
            if (History is null) change.Execute();
            else History.Push(change);
        }
        return Task.CompletedTask;
    }

    private async Task OnInlineEditKey(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
        {
            _inlineEditElement = null;
            _inlineEditValue = string.Empty;
        }
        else if (e.Key == "Enter" && !e.ShiftKey)
        {
            await CommitInlineEdit();
        }
        else
        {
            return;
        }

        try { await _pageRef.FocusAsync(preventScroll: true); }
        catch (JSDisconnectedException) { }
    }

    private static bool IsDataKind(ElementViewModel e)
        => e.Kind == DesignerElementKind.TextBox && (e.Content.IsFormatted || !string.IsNullOrEmpty(e.Expression));

    private bool IsBold(ElementViewModel item) => Report.DesignColors(item).Font?.Style.HasFlag(FontStyle.Bold) == true;

    private string AlignClass(ElementViewModel e) => Report.DesignColors(e).HorizontalAlignment switch
    {
        HorizontalAlignment.Right => "txt-right",
        HorizontalAlignment.Center => "txt-center",
        _ => string.Empty,
    };

    private int RotationStep()
    {
        if (SelectedElement is null || _inlineEditElement is not null) return -1;
        var items = (Session?.EditableItems ?? Report.Bands.SelectMany(band => band.Elements)).Where(item => item.IsSelected).ToArray();
        return Features.Formatting.RotationSelection.Step(items);
    }

    private static double ContentAngle(ElementViewModel item) =>
        item.Kind == DesignerElementKind.External && item.ToElement() is IRotationTarget target
            ? target.Angle : item.Content.Angle;

    private string? ContentOrientation(ElementViewModel item)
    {
        double angle = ContentAngle(item);
        if (angle == 0 || !Reporting.Geometry.TextRotation.IsSupported(angle)) return null;
        var frame = new Reporting.Geometry.TextRotation(item.Bounds, angle);
        var width = PxStr(frame.LocalBounds.Width.ToMm());
        var height = PxStr(frame.LocalBounds.Height.ToMm());
        var style = Report.DesignColors(item);
        var alignment = style.VerticalAlignment switch
        {
            VerticalAlignment.Middle => "center",
            VerticalAlignment.Bottom => "flex-end",
            _ => "flex-start"
        };
        var wrap = style.WordWrap ? "pre-wrap" : "pre";
        return $"inset:auto;left:50%;top:50%;width:{width}px;height:{height}px;" +
            $"align-items:{alignment};white-space:{wrap};--angle-wrap:{wrap};" +
            $"transform:translate(-50%,-50%) rotate({angle.ToString(System.Globalization.CultureInfo.InvariantCulture)}deg);";
    }

    private string ElementStyle(ElementViewModel e)
    {
        // All CSS numerics must be invariant-formatted — see PxStr docstring above.
        var x = PxStr(e.X.ToMm());
        var y = PxStr(e.Y.ToMm());
        var w = PxStr(e.Width.ToMm());
        var h = PxStr(e.Height.ToMm());
        var style = Report.DesignColors(e);
        var font = style.Font ?? Reporting.Styling.Font.Default;
        var sizePx = (font.Size * 25.4 * PxPerMm / 72).ToString("F3", CultureInfo.InvariantCulture);
        var decoration = (font.Style.HasFlag(FontStyle.Underline), font.Style.HasFlag(FontStyle.Strikeout)) switch
        {
            (true, true) => "underline line-through",
            (true, false) => "underline",
            (false, true) => "line-through",
            _ => "none"
        };
        var color = ColorCssConverter.Css((style.ForeColor ?? e.ForeColor).Resolve(Palette));
        var start = style.BackgroundColor ?? style.BackgroundGradientEndColor;
        var fill = ColorCssConverter.Fill(start?.Resolve(Palette), style.BackgroundGradientEndColor?.Resolve(Palette), style.BackgroundGradient, style.BackgroundGradientAngle);
        var background = start is null ? "" : $"background:{fill};";
        return $"left:{x}px;top:{y}px;width:{w}px;height:{h}px;font-size:{sizePx}px;color:{color};{background}" +
            $"font-family:{Reporting.Fonts.ReportFontCss.Quote(font.Family)};font-style:{(font.Style.HasFlag(FontStyle.Italic) ? "italic" : "normal")};text-decoration:{decoration};";
    }

    /// <summary>If the element has bound text/expression, surface its raw value as a tooltip
    /// so the user can read content that gets clipped by the WYSIWYG overflow.</summary>
    private static string? OverflowTitle(ElementViewModel e) => e.Kind switch
    {
        DesignerElementKind.Label => string.IsNullOrEmpty(e.Text) ? null : e.Text,
        DesignerElementKind.TextBox or DesignerElementKind.Barcode or DesignerElementKind.QrCode =>
            string.IsNullOrEmpty(e.Expression) ? null : e.Expression,
        _ => null,
    };

    // Passive previews are inert. The active frame uses the regular component gestures.
    private const int MaxNestDepth = 32;

    private RenderFragment RenderChild(ElementViewModel child, int depth) => builder => RenderChildCore(builder, child, depth);

    private void RenderChildCore(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, ElementViewModel child, int depth)
    {
        builder.OpenElement(0, "div");
        // Key by the child VM instance so Blazor matches by identity across structural mutations (a sibling
        // removed from the middle, reordered, etc.) — the recursive builder reuses sequence numbers, so
        // without a key the diff could retain stale DOM or graft the wrong sibling's attributes.
        builder.SetKey(child);
        var cls = "el el-child"
            + (child.IsSelected ? " is-selected" : null)
            + (IsDataKind(child) ? " is-data" : null)
            + (IsBold(child) ? " bold" : null)
            + (AlignClass(child) is { Length: > 0 } a ? " " + a : null);
        builder.AddAttribute(1, "class", cls);
        builder.AddAttribute(1, "data-child-id", child.Id);
        builder.AddAttribute(2, "data-invisible", child.IsVisible ? null : "true");
        builder.AddAttribute(2, "style", ElementStyle(child) + (child.IsVisible ? string.Empty : "opacity:0.4;"));
        builder.AddAttribute(3, "title", OverflowTitle(child));
        // A standalone BandCanvas has no group navigation. Keep direct child selection there.
        if (Session is null)
        {
            builder.AddAttribute(4, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this,
                e => OnElementClicked(child, e)));
            builder.AddEventStopPropagationAttribute(5, "onclick", true);
            builder.AddEventStopPropagationAttribute(6, "onpointerdown", true);
            builder.AddAttribute(7, "ondblclick", EventCallback.Factory.Create<MouseEventArgs>(this,
                () => OnElementDoubleClicked(child)));
            builder.AddEventStopPropagationAttribute(8, "ondblclick", true);
        }
        builder.OpenElement(9, "div");
        builder.AddAttribute(10, "class", "el-content");
        builder.AddAttribute(11, "style", ContentOrientation(child));
        builder.AddContent(12, ElementInner(child));
        builder.CloseElement();

        if (child != Session?.EditingGroup && child.Kind == DesignerElementKind.Rectangle && child.Children.Count > 0 && depth < MaxNestDepth)
        {
            builder.OpenElement(13, "div");
            builder.AddAttribute(14, "class", "el-children");
            builder.AddAttribute(14, "style", ContentOrientation(child));
            foreach (var grand in child.Children)
            {
                RenderChildCore(builder, grand, depth + 1);
            }
            builder.CloseElement();
        }

        if (child.IsSelected)
        {
            builder.OpenElement(15, "div");
            builder.AddAttribute(16, "class", "selection-ring");
            builder.AddAttribute(17, "aria-hidden", "true");
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private RenderFragment ElementInner(ElementViewModel e) => builder =>
    {
        switch (e.Kind)
        {
            case DesignerElementKind.Label:
                builder.AddContent(0, e.Text);
                break;

            case DesignerElementKind.TextBox:
                if (e.Content.IsFormatted)
                {
                    builder.OpenComponent<RichTextPreview>(0);
                    builder.AddAttribute(1, nameof(RichTextPreview.Item), e);
                    builder.CloseComponent();
                    break;
                }
                var expr = string.IsNullOrEmpty(e.Expression) ? "{expression}" : e.Expression;
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "style", "color:inherit;font-family:inherit;");
                builder.AddContent(2, expr);
                builder.CloseElement();
                break;

            case DesignerElementKind.Line:
                builder.OpenComponent<LinePreview>(0);
                builder.AddAttribute(1, nameof(LinePreview.Direction), e.Line.Direction);
                builder.AddAttribute(2, nameof(LinePreview.Pen), e.Line.Pen);
                builder.AddAttribute(3, nameof(LinePreview.Palette), Palette);
                builder.AddAttribute(4, nameof(LinePreview.PixelsPerMillimeter), PxPerMm);
                builder.AddAttribute(5, nameof(LinePreview.Bounds), e.Bounds);
                builder.CloseComponent();
                break;

            case DesignerElementKind.Rectangle:
                builder.OpenElement(0, "span");
                var bg = ColorCssConverter.Css(e.FillColor?.Resolve(Palette));
                builder.AddAttribute(1, "style", $"display:block;width:100%;height:100%;background:{bg};border:1px solid currentColor;box-sizing:border-box;");
                builder.CloseElement();
                break;

            case DesignerElementKind.Ellipse:
                builder.OpenElement(0, "span");
                var bg2 = ColorCssConverter.Css(e.FillColor?.Resolve(Palette));
                builder.AddAttribute(1, "style", $"display:block;width:100%;height:100%;background:{bg2};border:1px solid currentColor;border-radius:50%;box-sizing:border-box;");
                builder.CloseElement();
                break;

            case DesignerElementKind.Image:
                // WYSIWYG for an embedded image (the common case): render the real bytes as a data-URI <img>,
                // honouring ImageSizing. Path/Expression sources can't resolve at design time → keep the box.
                if (e.InlineImageData is { Length: > 0 } imgBytes)
                {
                    builder.OpenElement(0, "img");
                    builder.AddAttribute(1, "src", ImageDataUri(imgBytes));
                    builder.AddAttribute(2, "alt", "");
                    builder.AddAttribute(3, "draggable", "false");
                    builder.AddAttribute(4, "style",
                        $"display:block;width:100%;height:100%;object-fit:{ObjectFit(e.ImageSizing)};{(e.ImageSizing == ImageSizing.Native ? "object-position:left top;" : "")}");
                    builder.CloseElement();
                }
                else
                {
                    builder.OpenElement(0, "span");
                    builder.AddAttribute(1, "style", "display:flex;align-items:center;justify-content:center;width:100%;height:100%;background:var(--bg-panel);border:1px dashed var(--text-tertiary);color:var(--text-tertiary);font-size:11px;");
                    builder.AddContent(2, e.ImagePath is { Length: > 0 } ? "🖼 " + e.ImagePath : T("Image"));
                    builder.CloseElement();
                }
                break;

            case DesignerElementKind.Chart:
            case DesignerElementKind.Gauge:
            case DesignerElementKind.DataBar:
            case DesignerElementKind.Sparkline:
            case DesignerElementKind.Indicator:
            case DesignerElementKind.Tablix:
            case DesignerElementKind.Barcode:
            case DesignerElementKind.QrCode:
            case DesignerElementKind.Map:
                // Representative design-time markup (stylised SVG / structural HTML grid, like SSRS/DevExpress) —
                // real data only in Preview.
                builder.AddMarkupContent(0, DesignViz.Markup(e, key => T(key)) ?? "");
                break;

            case DesignerElementKind.External:
                var visual = (e.ToElement() as Reporting.Components.ReportComponentElement)?.CreateVisual(CultureInfo.CurrentCulture);
                builder.AddContent(0, visual is LabelElement label ? label.Text : T(e.KindLabel));
                break;

            case DesignerElementKind.Subreport:
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "style", "display:flex;align-items:center;justify-content:center;width:100%;height:100%;background:var(--bg-panel);border:1px dashed var(--text-tertiary);color:var(--text-tertiary);font-size:11px;");
                // Placeholder caption from the single per-element source ([ToolboxElement] via ToolboxCatalog).
                builder.AddContent(2, T(ToolboxCatalog.For(e.Kind).PreviewLabel ?? "Element"));
                builder.CloseElement();
                break;
        }
    };

    // CSS object-fit for each ImageSizing (mirrors the runtime image renderer's intent on the design canvas).
    private static string ObjectFit(ImageSizing sizing) => sizing switch
    {
        ImageSizing.Stretch => "fill",
        ImageSizing.Fit => "contain",
        ImageSizing.Fill => "cover",
        ImageSizing.Native => "none",
        _ => "contain",
    };

    private static string ImageDataUri(byte[] bytes)
        => $"data:{SniffImageMime(bytes)};base64,{Convert.ToBase64String(bytes)}";

    // Detect the MIME from the magic bytes so the data-URI is correct (browsers also sniff, but be explicit).
    private static string SniffImageMime(byte[] b)
        => b.Length >= 4 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 ? "image/png"
        : b.Length >= 2 && b[0] == 0xFF && b[1] == 0xD8 ? "image/jpeg"
        : b.Length >= 3 && b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46 ? "image/gif"
        : b.Length >= 2 && b[0] == 0x42 && b[1] == 0x4D ? "image/bmp"
        : b.Length >= 1 && b[0] == 0x3C ? "image/svg+xml"
        : "image/png";

    public async ValueTask DisposeAsync()
    {
        await Task.CompletedTask;
    }
}
