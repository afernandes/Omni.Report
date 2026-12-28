using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
using Reporting.Layout.Tabular;
using Reporting.Styling;
using MatrixPlans = System.Collections.Generic.Dictionary<Reporting.Elements.ReportElement, Reporting.Layout.Internal.TablixRenderer.MatrixPlan>;

namespace Reporting.Layout.Internal;

/// <summary>
/// Converts a single <see cref="IBand"/> + expression context + origin into a list of
/// positioned <see cref="LayoutPrimitive"/> instances, and reports the band's actual height
/// (which can differ from the declared height when CanGrow / CanShrink kick in).
/// </summary>
internal sealed class BandRenderer
{
    private readonly Dictionary<string, int> _barcodeOccurrences = new(StringComparer.Ordinal);
    private readonly Reporting.Barcode.Gs1.Gs1DigitalLink? _digitalLink;
    private readonly int _gs1Year = DateTimeOffset.UtcNow.Year;
    private readonly Action<PaginationDiagnostic>? _onDiagnostic;
    private readonly ExpressionEvaluator _evaluator;
    private readonly StyleCompositionCache _styleCache = new();
    private readonly Reporting.Maps.MapShapeCatalog _mapShapes;
    private readonly ImageDataResolver _images;
    private readonly CancellationToken _cancellationToken;
    private readonly TemplateRenderer _templates;
    private readonly TextElementRenderer _text;
    private readonly Dictionary<string, (TextBoxElement Box, TextStyle Style, int Page, string? Format, DrawTextPrimitive Block)> _measuredText = new();

    private DrawTextPrimitive FormattedBlock(TextBoxElement box, Rectangle bounds, TextStyle style,
        IReportExpressionContext context, string? format, bool measuring)
    {
        if (_measuredText.TryGetValue(box.Id, out var entry) && entry.Box == box && entry.Style == style &&
            entry.Page == context.PageNumber && entry.Format == format && entry.Block.Bounds.Width == bounds.Width)
        {
            if (!measuring) _measuredText.Remove(box.Id);
            return entry.Block with { Bounds = bounds with { Height = entry.Block.Bounds.Height } };
        }
        var block = _text.Compose(box, new DrawTextPrimitive
        {
            Text = string.Empty,
            Style = style,
            Bounds = bounds,
            SourceElementId = box.Id
        }, context, format, resize: true);
        if (measuring) _measuredText[box.Id] = (box, style, context.PageNumber, format, block);
        return block;
    }

    private readonly ElementNavigation _navigation;
    private readonly IReadOnlyDictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> _dataSources;
    private readonly string? _primarySource;
    private readonly ExpressionTest? _expressionTest;
    private readonly MasterMatrixScope? _masterMatrices;

    /// <summary>Renders a <see cref="SubreportElement"/> at the given absolute bounds into a list of
    /// primitives. Supplied by the paginator (which can recurse into a child report); null in
    /// contexts that don't support subreports (the element then renders nothing).</summary>
    private readonly Func<SubreportElement, Rectangle, IReportExpressionContext, IReadOnlyList<LayoutPrimitive>>? _renderSubreport;

    /// <summary>Resolves a Web-Mercator basemap tile to image bytes. Null = vector-only maps.</summary>
    private readonly Func<MapTileRequest, byte[]?>? _mapTileResolver;

    /// <summary>Flattened named-style table (BasedOn chains pre-resolved) for <see cref="Style.BasedOn"/> lookup.
    /// Null/empty = no named styles.</summary>
    private readonly IReadOnlyDictionary<string, Style>? _namedStyles;

    // Flat tables depend only on the number of dataset rows. Matrix plans belong to individual band occurrences.
    private readonly ITextMeasurer _measurer;
    private readonly Dictionary<ReportElement, Unit> _flatGridHeights = new(ReferenceEqualityComparer.Instance);

    public BandRenderer(
        ExpressionEvaluator evaluator,
        TemplateRenderer templates,
        ITextMeasurer measurer,
        IReadOnlyDictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>>? dataSources = null,
        string? primarySource = null,
        Func<SubreportElement, Rectangle, IReportExpressionContext, IReadOnlyList<LayoutPrimitive>>? renderSubreport = null,
        Func<MapTileRequest, byte[]?>? mapTileResolver = null,
        IReadOnlyDictionary<string, Style>? namedStyles = null,
        CancellationToken cancellationToken = default,
        MasterMatrixScope? masterMatrices = null, ExpressionTest? expressionTest = null,
        Reporting.Maps.MapShapeCatalog? mapShapes = null, Action<PaginationDiagnostic>? onDiagnostic = null,
        Reporting.Barcode.Gs1.Gs1DigitalLink? digitalLink = null)
    {
        _digitalLink = digitalLink;
        _onDiagnostic = onDiagnostic;
        _evaluator = evaluator;
        _images = new ImageDataResolver(evaluator);
        _cancellationToken = cancellationToken;
        _templates = templates;
        _measurer = measurer;
        _text = new TextElementRenderer(evaluator, templates, measurer) { NamedStyles = namedStyles };
        _navigation = new ElementNavigation(_text, templates);
        _dataSources = dataSources ?? new Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>>();
        _primarySource = primarySource;
        _masterMatrices = masterMatrices;
        _expressionTest = expressionTest;
        _renderSubreport = renderSubreport;
        _mapTileResolver = mapTileResolver;
        _mapShapes = mapShapes ?? Reporting.Maps.MapShapeRegistry.Snapshot();
        _namedStyles = namedStyles;
    }

    /// <summary>Renders <paramref name="band"/> at the given origin and returns the resulting
    /// primitives along with the actual band height.</summary>
    public BandLayout Render(IBand band, Point origin, IReportExpressionContext ctx, MatrixPlans? matrixPlans = null, Unit width = default)
    {
        var primitives = new List<LayoutPrimitive>();
        // Accumulate the true content extent from zero (each element's effective bottom, grown/shrunk).
        // The declared band.Height is applied as a FLOOR afterwards — unless the band opts into shrinking.
        Unit contentExtent = Unit.Zero;
        bool allowShrink = band is DetailBand { CanShrink: true };

        foreach (var rawElement in band.Elements)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            contentExtent = RenderElement(rawElement, origin, origin, primitives, ctx, contentExtent, matrixPlans, out var shrinkSafe);
            allowShrink &= shrinkSafe;
        }

        // Band-level CanShrink (opt-in) lets the band collapse below its declared height to wrap its content,
        // pulling the next band up. Without it, band.Height stays the floor (historical grow-only behaviour).
        var height = EffectiveBandHeight(band, contentExtent, allowShrink);
        return new BandLayout(ComposeBand(band, origin, width, height, ctx, primitives), height);
    }

    internal IReadOnlyList<LayoutPrimitive> ComposeBand(IBand band, Point origin, Unit width, Unit height,
        IReportExpressionContext context, IReadOnlyList<LayoutPrimitive> content)
    {
        var role = band.Kind switch
        {
            BandKind.ReportHeader => RowKind.Title,
            BandKind.PageHeader => RowKind.Header,
            BandKind.GroupHeader => RowKind.GroupHeader,
            BandKind.GroupFooter => RowKind.Subtotal,
            BandKind.ReportFooter => RowKind.Total,
            BandKind.PageFooter => RowKind.PageFooter,
            _ => RowKind.Detail
        };
        if (role != RowKind.Detail)
        {
            LayoutPrimitive[]? tagged = null;
            for (int i = 0; i < content.Count; i++)
            {
                if (content[i] is not DrawTextPrimitive { RowRole: null } text) continue;
                tagged ??= content.ToArray();
                tagged[i] = text with { RowRole = role };
            }
            content = tagged ?? content;
        }
        if (width <= Unit.Zero || height <= Unit.Zero) return content;
        Color? color = band switch
        {
            DetailBand detail => detail.BackgroundColor,
            ReportBand section => section.BackgroundColor,
            _ => null,
        };
        if (band.PropertyExpressions.TryGetValue(nameof(DetailBand.BackgroundColor), out var expression))
        {
            var raw = _evaluator.Evaluate(expression, context);
            if (!PropertyPathBinder.TryCoerce(raw, typeof(Color?), context.Culture, out var value))
            {
                throw new InvalidOperationException("BackgroundColor requires a report color or a hex color string.");
            }
            color = (Color?)value;
        }
        if (band.ConditionalFormats.Count > 0)
        {
            var style = StyleResolver.ResolveRules(new Style(BackgroundColor: color), band.ConditionalFormats,
                _evaluator, context, _namedStyles);
            var bounds = new Rectangle(origin.X, origin.Y, width, height);
            var output = new List<LayoutPrimitive>(content.Count + 5);
            if (StyleResolver.BackgroundBrush(style) is { IsVisible: true } brush)
            {
                output.Add(new DrawRectanglePrimitive { Bounds = bounds, Fill = brush, IsBackground = true });
            }
            output.AddRange(content);
            ShapeRenderer.EmitBorder(output, style.Border, bounds, band.Kind.ToString());
            return output;
        }
        if (color is not { A: > 0 } fill) return content;
        return [new DrawRectanglePrimitive
        {
            Bounds = new Rectangle(origin.X, origin.Y, width, height),
            Fill = new BrushStyle(fill),
            IsBackground = true,
        }, .. content];
    }

    /// <summary>Renders a SUBSET of a band's elements at a shifted <paramref name="origin"/>. The paginator's
    /// band-split path uses this to emit one slice of an oversized band per page: passing
    /// <c>origin.Y = pageY - sliceTop</c> rebases an element at band-Y <c>ey</c> to <c>pageY + (ey - sliceTop)</c>,
    /// so the slice starts at the top of the new page. Returns the primitives only — the caller controls how
    /// much vertical space the slice consumes.</summary>
    public IReadOnlyList<LayoutPrimitive> RenderElements(IEnumerable<ReportElement> elements, Point origin, IReportExpressionContext ctx, MatrixPlans? matrixPlans)
    {
        var primitives = new List<LayoutPrimitive>();
        Unit ignored = Unit.Zero;
        foreach (var rawElement in elements)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            ignored = RenderElement(rawElement, origin, origin, primitives, ctx, ignored, matrixPlans, out _);
        }
        return primitives;
    }

    /// <summary>True when a Tablix should paginate by row across pages — i.e. it has not opted out via
    /// <see cref="TablixElement.KeepTogether"/>. Applies to BOTH crosstab (matrix) and flat tables; the actual
    /// split only fires when the grid overflows the page (a table that fits renders whole, unchanged).</summary>
    internal static bool CanPaginateTablix(ReportElement element)
        => element is TablixElement t && !t.KeepTogether;

    /// <summary>Renders one TILE of a Tablix at <paramref name="origin"/>, fitting within <paramref name="maxHeight"/>
    /// (vertically) and the column window from <paramref name="startCol"/>, beginning at row
    /// <paramref name="startRow"/>. Routes to the matrix or flat renderer. Returns the tile primitives, its height,
    /// the next un-emitted row, and the next un-emitted value column (each <c>-1</c> when that axis is complete) so
    /// the paginator can continue a too-tall / too-wide Tablix on the following page tiles.</summary>
    internal (IReadOnlyList<LayoutPrimitive> Primitives, Unit Height, int NextRow, int NextCol) RenderTablixTile(
        TablixElement tablix, Point origin, IReportExpressionContext ctx, int startRow, int startCol, Unit maxHeight, Unit maxWidth, MatrixPlans? matrixPlans)
    {
        // A matrix that opts into horizontal tiling (MinColumnWidth set) uses the page's available width as its
        // budget so the columns tile across pages; any other Tablix renders at its declared width (unchanged).
        var widthBudget = tablix.IsMatrix() && tablix.MinColumnWidth > Unit.Zero
            ? maxWidth - tablix.Bounds.X
            : tablix.Bounds.Width;
        var bounds = new Rectangle(
            origin.X + tablix.Bounds.X,
            origin.Y + tablix.Bounds.Y,
            widthBudget,
            maxHeight);
        var (template, rows) = ResolveTablix(tablix, tablix, ctx);
        if (startRow == 0 && startCol == 0) ObserveExpression(tablix, ctx);
        int nextRow = -1, nextCol = -1;
        Unit height;
        List<LayoutPrimitive> prims;
        if (template.IsMatrix())
        {
            var plan = GetMatrixPlan(tablix, template, rows, ctx, matrixPlans);
            if (plan is null)
            {
                // An empty matrix occupies its declared height and may display its NoRowsMessage once.
                var emptyBounds = bounds with { Height = tablix.Bounds.Height < maxHeight ? tablix.Bounds.Height : maxHeight };
                prims = TablixRenderer.Render(template, emptyBounds, rows, _evaluator, _templates, ctx, _namedStyles, out height);
            }
            else
            {
                prims = TablixRenderer.RenderMatrixTile(template, plan, bounds, _evaluator, ctx, _namedStyles,
                    startRow, maxHeight, startCol, out nextRow, out nextCol, out height, _measurer, _expressionTest);
            }
        }
        else if (rows.Count == 0 && !string.IsNullOrEmpty(template.NoRowsMessage))
        {
            var emptyBounds = bounds with { Height = tablix.Bounds.Height < maxHeight ? tablix.Bounds.Height : maxHeight };
            prims = TablixRenderer.Render(template, emptyBounds, rows, _evaluator, _templates, ctx, _namedStyles, out height);
        }
        else
        {
            prims = TablixRenderer.RenderFlatSlice(template, bounds, rows, _evaluator, _templates, ctx, _namedStyles,
                startRow, maxHeight, out _, out nextRow, out height, _measurer, _text, _expressionTest);
        }
        // Same Style.Border the whole-table path draws in RenderElement, around each page slice / column tile, so a
        // bordered table keeps its outline once it starts paginating.
        var tileBounds = new Rectangle(bounds.X, bounds.Y, DrawnWidth(prims, bounds.X, widthBudget), height);
        var tileStyle = ResolveEffectiveStyle(tablix, ctx);
        if (StyleResolver.BackgroundBrush(tileStyle) is { IsVisible: true } tileFill)
        {
            prims.Insert(0, new DrawRectanglePrimitive
            {
                Bounds = tileBounds,
                Fill = tileFill,
                IsBackground = true,
                SourceElementId = tablix.Id
            });
        }
        ShapeRenderer.EmitBorder(prims, tileStyle.Border, tileBounds, tablix.Id);
        return (prims, height, nextRow, nextCol);
    }

    // A column tile may draw fewer columns than its width budget, so its outline follows what was actually drawn.
    private static Unit DrawnWidth(List<LayoutPrimitive> primitives, Unit left, Unit fallback)
    {
        var right = left;
        foreach (var primitive in primitives)
        {
            var edge = primitive.Bounds.X + primitive.Bounds.Width;
            if (edge > right) right = edge;
        }
        return right > left ? right - left : fallback;
    }

    /// <summary>The effective bottom of a single element in band-space (its <c>Bounds.Y</c> + the height it
    /// will actually render at, honouring CanGrow/CanShrink on a TextBox and the same effective style the
    /// renderer uses). Shared by <see cref="Measure"/> and the paginator's split cut so both agree.
    /// An invisible element contributes nothing (returns zero).</summary>
    internal Unit EffectiveElementBottom(ReportElement rawElement, IReportExpressionContext ctx, MatrixPlans? matrixPlans)
        => EffectiveElementBottom(rawElement, ctx, matrixPlans, out _);

    private Unit EffectiveElementBottom(ReportElement rawElement, IReportExpressionContext ctx, MatrixPlans? matrixPlans, out bool shrinkSafe)
    {
        var element = rawElement.PropertyExpressions.Count == 0
            ? rawElement
            : ApplyPropertyExpressions(rawElement, ctx, measuring: true);
        if (!element.Visible)
        {
            shrinkSafe = IsShrinkSafe(element);
            return Unit.Zero;
        }
        element = ProjectComponent(element, ctx);
        TextElementRenderer.ValidateRotation(element);
        shrinkSafe = IsShrinkSafe(element);
        if (element is TextBoxElement tb && (tb.CanGrow || tb.CanShrink))
        {
            var effectiveStyle = ResolveEffectiveStyle(element, ctx);
            var style = TextElementRenderer.BuildTextStyle(effectiveStyle);
            if (tb.Angle != 0) style = style with { Angle = tb.Angle };
            if (TextElementRenderer.IsFormatted(tb))
            {
                var measured = FormattedBlock(tb, element.Bounds, style, ctx, effectiveStyle.Format, true);
                return element.Bounds.Y + measured.Bounds.Height;
            }
            var text = _text.ResolveText(tb.Expression, ctx, effectiveStyle.Format);
            return element.Bounds.Y + _text.MeasureHeight(text, element.Bounds, style, tb.CanGrow, tb.CanShrink);
        }
        // A paginating Tablix (matrix OR flat) grows to its grid height; measure that true extent (not the
        // declared bounds) so the band's split decision fires and the table paginates by row. A table that fits
        // its declared bounds is unchanged (max below keeps the declared floor); KeepTogether Tablixes stay
        // atomic. Mirrors the height RenderElement grows the band to.
        if (CanPaginateTablix(element))
        {
            var tablix = (TablixElement)element;
            Unit gridHeight;
            if (tablix.IsMatrix())
            {
                var (template, rows) = ResolveTablix(tablix, rawElement, ctx);
                var plan = GetMatrixPlan(rawElement, template, rows, ctx, matrixPlans);
                gridHeight = plan?.GridHeight(tablix.Bounds.Height) ?? tablix.Bounds.Height;
            }
            else if (TablixRenderer.CanGrow(tablix) || !_flatGridHeights.TryGetValue(rawElement, out gridHeight))
            {
                var (template, rows) = ResolveTablix(tablix, rawElement, ctx);
                if (TablixRenderer.UsesTemplate(template) && (rows.Count > 0 || string.IsNullOrEmpty(template.NoRowsMessage)))
                {
                    gridHeight = TablixRenderer.MeasureTemplate(template, tablix.Bounds, rows,
                        _evaluator, _templates, ctx, _namedStyles, _measurer, _text);
                }
                else
                {
                    _ = TablixRenderer.Render(template, tablix.Bounds, rows, _evaluator, _templates, ctx, _namedStyles, out gridHeight);
                }
                _flatGridHeights[rawElement] = gridHeight;
            }
            return element.Bounds.Y + (gridHeight > element.Bounds.Height ? gridHeight : element.Bounds.Height);
        }
        return element.Bounds.Bottom;
    }

    /// <summary>Whether an element's rendered height is exactly what <see cref="Measure"/> predicts. Shrinking
    /// a band drops the declared-height floor, so the page-fit pre-check (Measure) MUST equal the emitted
    /// height (Render); elements that grow beyond their declared bounds at render time (a Tablix to its grid
    /// height, a container Rectangle to its children) would break that equality, so a band containing one
    /// keeps its declared height instead of shrinking. Text/Label/Line/Image/Chart/etc. measure exactly.</summary>
    private static bool IsShrinkSafe(ReportElement e) => e switch
    {
        TablixElement => false,
        RectangleElement r when r.Children.Count > 0 => false,
        _ => true,
    };

    /// <summary>Final band height: the content extent when the band opts into shrinking (and actually has
    /// content), otherwise the declared height as a floor. Single source of truth shared by Render and
    /// Measure so the page-fit pre-check and the emission never disagree.</summary>
    private static Unit EffectiveBandHeight(IBand band, Unit contentExtent, bool allowShrink)
        => allowShrink && contentExtent > Unit.Zero ? contentExtent : Max(band.Height, contentExtent);

    private static Unit Max(Unit a, Unit b) => a > b ? a : b;

    private static ReportElement ProjectComponent(ReportElement element, IReportExpressionContext context)
    {
        if (element is not Reporting.Components.ReportComponentElement component) return element;
        var visual = component.CreateVisual(context.Culture);
        if (visual is null or Reporting.Components.ReportComponentElement)
            throw new InvalidOperationException($"Component '{component.GetType().Name}' must return a native visual.");
        if (component is IRotationTarget target)
        {
            TextElementRenderer.ValidateRotation(component);
            if (visual is not IRotationTarget native)
                throw new InvalidOperationException($"Component '{component.GetType().Name}' must return a rotatable visual.");
            visual = native.WithAngle(target.Angle);
        }
        return visual with
        {
            Id = element.Id,
            Name = element.Name,
            Bounds = element.Bounds,
            Style = element.Style,
            Visible = element.Visible,
            ConditionalFormats = element.ConditionalFormats,
            Bookmark = element.Bookmark,
            DocumentMapLabel = element.DocumentMapLabel,
            Action = element.Action,
            ToggleItemId = element.ToggleItemId,
            InitiallyHidden = element.InitiallyHidden
        };
    }

    /// <summary>Renders a single element — and, for a container <see cref="RectangleElement"/>, its
    /// <see cref="RectangleElement.Children"/> recursively — at <paramref name="parentOffset"/>, appending the
    /// resulting primitives and returning the updated band height. Children are positioned RELATIVE to their
    /// rectangle (<paramref name="parentOffset"/> shifts to the rect's top-left for the nested call), while
    /// <paramref name="bandOrigin"/> stays fixed so a nested child still grows the band correctly. Rotated frames measure locally and clip to their physical bounds.</summary>
    private Unit RenderElement(ReportElement rawElement, Point parentOffset, Point bandOrigin,
        List<LayoutPrimitive> primitives, IReportExpressionContext ctx, Unit actualHeight, MatrixPlans? matrixPlans, out bool shrinkSafe, DrawTextPrimitive? continuation = null,
        bool insideRotation = false, Rectangle? parentArea = null)
    {
        // Apply per-property expression bindings first, so visibility/bounds/style overrides take
        // effect before everything below. No bindings → zero cost, same instance.
        var element = rawElement.PropertyExpressions.Count == 0
            ? rawElement
            : ApplyPropertyExpressions(rawElement, ctx);

        if (!element.Visible)
        {
            shrinkSafe = IsShrinkSafe(element);
            return actualHeight;
        }
        element = ProjectComponent(element, ctx);
        if (insideRotation && element is not (TextElement or LineElement or RectangleElement or EllipseElement or ImageElement or BarcodeElement))
        {
            throw new LayoutExpressionValidationException(new LayoutExpressionDiagnostic(
                (element.Name ?? element.Id) + " (" + element.GetType().Name + ").Angle", Reporting.Metadata.ReportEvaluationPhase.Layout,
                "InvalidRotation", ["This control cannot be placed in a rotated container."]));
        }
        TextElementRenderer.ValidateRotation(element);
        shrinkSafe = IsShrinkSafe(element);
        var elementBounds = new Rectangle(
            parentOffset.X + element.Bounds.X,
            parentOffset.Y + element.Bounds.Y,
            element.Bounds.Width,
            element.Bounds.Height);

        var effectiveStyle = ResolveEffectiveStyle(element, ctx);
        ObserveExpression(_expressionTest?.Rules is null ? rawElement : element, ctx, effectiveStyle.Format);
        var style = TextElementRenderer.BuildTextStyle(effectiveStyle);
        if (element is TextElement { Angle: not 0 } caption) style = style with { Angle = caption.Angle };

        // Style.BackgroundColor paints as a background fill behind the element (previously dropped everywhere
        // except Tablix cells). Emitted before the content so text/image draws on top; its bounds are
        // patched below if the element grows (CanGrow), so the fill always matches the final size.
        int bgIndex = -1;
        // BackgroundColor (start) → BackgroundGradientEndColor (end) along BackgroundGradient; BackgroundBrush centralises the
        // null-start fallback so an imported gradient without a BackgroundColor still paints.
        var conditionalShape = element is RectangleElement or EllipseElement && element.ConditionalFormats.Count > 0;
        if (!conditionalShape && StyleResolver.BackgroundBrush(effectiveStyle) is { } bgBrush)
        {
            bgIndex = primitives.Count;
            primitives.Add(new DrawRectanglePrimitive
            {
                Bounds = elementBounds,
                SourceElementId = element.Id,
                Fill = bgBrush,
                IsBackground = true,
                CornerRadius = element is RectangleElement rounded ? rounded.CornerRadius : Unit.Zero,
            });
        }

        // Style.BackgroundImage paints behind the content (on top of any BackgroundColor), stretched to bounds.
        // Like BackgroundColor, it sits before linkFrom so it gets no Action/link, and is grown with CanGrow below.
        int bgImageIndex = -1;
        if (effectiveStyle.BackgroundImage is { } bgImage)
        {
            var bgBytes = _images.ResolveBackgroundBytes(bgImage, ctx);
            if (bgBytes.Count > 0)
            {
                bgImageIndex = primitives.Count;
                primitives.Add(new DrawImagePrimitive
                {
                    Bounds = elementBounds,
                    SourceElementId = element.Id,
                    Data = bgBytes,
                    Sizing = ImageSizing.Stretch,
                });
            }
        }

        int linkFrom = primitives.Count;
        // Upper bound for THIS element's Action/Bookmark/DocMapLabel propagation. A container rectangle
        // appends its children's primitives to the same list, but each child already ran its own tail
        // during recursion — so the parent's tail must stop before them, or it would clobber/leak the
        // rect's link onto every child. The rect arm sets this to its pre-children count; -1 = "all".
        int linkTo = -1;
        // Where Style.Border is drawn: the element's box, or its final size when it grows/shrinks (TextBox, Tablix).
        var borderBounds = elementBounds;
        switch (element)
        {
            case LabelElement lbl:
                primitives.Add(_text.EmitText(lbl.Text, elementBounds, style, lbl.Id));
                RecordReportItem(lbl, lbl.Text, ctx);
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, growsTo: null);
                break;

            case TextBoxElement tb:
                DrawTextPrimitive rendered;
                if (TextElementRenderer.IsFormatted(tb))
                {
                    rendered = continuation ?? FormattedBlock(tb, elementBounds, style, ctx, effectiveStyle.Format, false);
                }
                else
                {
                    var resolved = _text.ResolveTextBoxValue(tb, ctx, effectiveStyle.Format);
                    rendered = resolved.ApplyTo(
                        _text.EmitText(resolved.Text, elementBounds, style, tb.Id, tb.CanGrow, tb.CanShrink), ctx);
                }
                var text = rendered.Text;
                primitives.Add(rendered);
                // Grow/shrink the background fill to the textbox's final height so it never clips.
                if (bgIndex >= 0 && rendered.Bounds.Height != elementBounds.Height)
                {
                    primitives[bgIndex] = ((DrawRectanglePrimitive)primitives[bgIndex]) with { Bounds = rendered.Bounds };
                }
                if (bgImageIndex >= 0 && rendered.Bounds.Height != elementBounds.Height)
                {
                    primitives[bgImageIndex] = ((DrawImagePrimitive)primitives[bgImageIndex]) with { Bounds = rendered.Bounds };
                }
                borderBounds = rendered.Bounds;
                // Publish this text box's value for ReportItems!Name.Value lookups in later bands.
                RecordReportItem(tb, text, ctx);
                actualHeight = MaxHeight(actualHeight, rendered.Bounds, bandOrigin, growsTo: tb.CanGrow ? rendered.Bounds : null);
                break;

            case LineElement line:
                primitives.Add(ShapeRenderer.EmitLine(line, elementBounds));
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case RectangleElement rect:
                // A uniform border strokes the rectangle itself, which keeps its rounded corners; per-side borders
                // become one line per visible side (square corners — a rounded outline cannot vary by side).
                bool uniformBorder = ShapeRenderer.IsUniform(effectiveStyle.Border);
                primitives.Add(new DrawRectanglePrimitive
                {
                    Bounds = elementBounds,
                    SourceElementId = rect.Id,
                    Pen = uniformBorder ? PenStyle.FromBorderSide(effectiveStyle.Border!.Top) : null,
                    Fill = conditionalShape ? StyleResolver.BackgroundBrush(effectiveStyle) : rect.FillColor is { } c ? new BrushStyle(c) : null,
                    CornerRadius = rect.CornerRadius,
                });
                if (!uniformBorder)
                {
                    ShapeRenderer.EmitBorder(primitives, effectiveStyle.Border, elementBounds, rect.Id);
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                // The rect owns ONLY its fill for link/bookmark purposes — children below get their own.
                linkTo = primitives.Count;
                int clipFrom = primitives.Count;
                var frame = new ContainerTransform(elementBounds, rect.Angle);
                var origin = rect.Angle == 0 ? elementBounds.Location : new Point(Unit.Zero, Unit.Zero);
                foreach (var child in rect.Children)
                {
                    var extent = RenderElement(child, origin, rect.Angle == 0 ? bandOrigin : origin,
                        primitives, ctx, rect.Angle == 0 ? actualHeight : Unit.Zero, matrixPlans, out _,
                        insideRotation: insideRotation || rect.Angle != 0, parentArea: frame.LocalBounds);
                    if (rect.Angle == 0) actualHeight = extent;
                }
                for (int i = clipFrom; i < primitives.Count; i++)
                {
                    var item = rect.Angle == 0 ? primitives[i] : primitives[i].Project(frame);
                    primitives[i] = ContainerClip.Apply(item, elementBounds, rect.CornerRadius);
                }
                break;

            case EllipseElement ellipse:
                primitives.Add(new DrawEllipsePrimitive
                {
                    Bounds = elementBounds,
                    SourceElementId = ellipse.Id,
                    Pen = ShapeRenderer.EllipsePen(effectiveStyle.Border),
                    Fill = conditionalShape ? StyleResolver.BackgroundBrush(effectiveStyle) : ellipse.FillColor is { } cf ? new BrushStyle(cf) : null,
                });
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case ImageElement image:
                var bytes = _images.ResolveImageBytes(image, ctx);
                if (bytes.Count > 0)
                {
                    primitives.Add(new DrawImagePrimitive
                    {
                        Bounds = elementBounds,
                        SourceElementId = image.Id,
                        Data = bytes,
                        Sizing = image.Sizing,
                        Angle = image.Angle,
                    });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case BarcodeElement barcode:
                var data = barcode.Gs1 is null ? null :
                    BarcodeInspector.InspectGs1(barcode, expr => _evaluator.Evaluate(expr, ctx), _gs1Year);
                var bcValue = data is not null ? data.HumanReadable ?? string.Empty :
                    barcode.PropertyExpressions.ContainsKey(nameof(BarcodeElement.Expression))
                        ? barcode.Expression
                        : _text.ResolveText(barcode.Expression, ctx);
                _expressionTest?.ObserveBarcode(barcode, bcValue, ctx, data);
                var symbol = BarcodeRenderer.Render(barcode, elementBounds, bcValue, style.ForeColor, style, out var warning, data, _measurer, _digitalLink);
                if (data is not null || barcode.Symbology == BarcodeSymbology.Pdf417)
                {
                    int occurrence = _barcodeOccurrences[barcode.Id] = _barcodeOccurrences.GetValueOrDefault(barcode.Id) + 1;
                    if (warning is not null)
                    {
                        string identifier = data?.Issues.FirstOrDefault()?.Ai is { } ai ? $" AI ({ai})" : string.Empty;
                        warning = warning with { Message = $"Occurrence {occurrence}.{identifier} {warning.Message}" };
                    }
                }
                if (warning is not null)
                {
                    _onDiagnostic?.Invoke(warning);
                }
                foreach (var p in symbol)
                {
                    primitives.Add(p with { IsVisual = true });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case ChartElement chart:
                foreach (var p in ChartRenderer.Render(chart, elementBounds, ResolveRows(), _evaluator, ctx, out _))
                {
                    primitives.Add(p with { IsVisual = true });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case SparklineElement sparkline:
                foreach (var p in KpiRenderer.RenderSparkline(sparkline, elementBounds, ResolveRows(sparkline.DataSetName), _evaluator, ctx))
                {
                    primitives.Add(p with { IsVisual = true });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case IndicatorElement indicator:
                foreach (var p in KpiRenderer.RenderIndicator(indicator, elementBounds, _evaluator, ctx))
                {
                    primitives.Add(p with { IsVisual = true });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case DataBarElement dataBar:
                foreach (var p in KpiRenderer.RenderDataBar(dataBar, elementBounds, _evaluator, ctx))
                {
                    primitives.Add(p with { IsVisual = true });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case GaugeElement gauge:
                foreach (var p in KpiRenderer.RenderGauge(gauge, elementBounds, _evaluator, ctx))
                {
                    primitives.Add(p with { IsVisual = true });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case TablixElement tablix:
                var (template, rows) = ResolveTablix(tablix, rawElement, ctx);
                var matrix = template.IsMatrix() ? GetMatrixPlan(rawElement, template, rows, ctx, matrixPlans) : null;
                var tablixPrims = TablixRenderer.Render(template, elementBounds, rows,
                                                        _evaluator, _templates, ctx, _namedStyles, out var tablixHeight, matrix, _measurer, _text, _expressionTest);
                foreach (var p in tablixPrims)
                {
                    primitives.Add(p);
                }
                var tablixGrown = new Rectangle(elementBounds.X, elementBounds.Y, elementBounds.Width, tablixHeight);
                if (bgIndex >= 0)
                {
                    primitives[bgIndex] = ((DrawRectanglePrimitive)primitives[bgIndex]) with { Bounds = tablixGrown };
                }
                borderBounds = tablixGrown;
                actualHeight = MaxHeight(actualHeight, tablixGrown, bandOrigin, tablixGrown);
                break;

            case MapElement mapEl:
                foreach (var p in MapRenderer.Render(mapEl, elementBounds, ResolveRows(mapEl.DataSetName), _evaluator, ctx, _mapTileResolver, _mapShapes))
                {
                    primitives.Add(p with { IsVisual = true });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case SubreportElement subreport when _renderSubreport is not null:
                foreach (var p in _renderSubreport(subreport, elementBounds, ctx))
                {
                    primitives.Add(p);
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;
        }

        // Every other element draws Style.Border on top of its content. Rectangle and ellipse stroke their own outline
        // above, and a line is itself a stroke.
        if (element is not (RectangleElement or EllipseElement or LineElement))
        {
            ShapeRenderer.EmitBorder(primitives, effectiveStyle.Border, borderBounds, element.Id);
        }

        if (parentArea is { } area &&
            (borderBounds.X < parentOffset.X || borderBounds.Y < parentOffset.Y ||
             borderBounds.Right > parentOffset.X + area.Width || borderBounds.Bottom > parentOffset.Y + area.Height))
        {
            _onDiagnostic?.Invoke(new("AREA002", element.Id, "Rendered content exceeds its container and is clipped."));
        }
        _navigation.Apply(element, ctx, primitives, linkFrom, linkTo);
        return actualHeight;
    }

    /// <summary>Consumes the measured block before slicing it into physical pages.</summary>
    internal DrawTextPrimitive PrepareContinuation(TextBoxElement box, IReportExpressionContext context)
    {
        var style = ResolveEffectiveStyle(box, context);
        return FormattedBlock(box, box.Bounds, TextElementRenderer.BuildTextStyle(style), context, style.Format, false);
    }

    internal IReadOnlyList<LayoutPrimitive> RenderContinuation(TextBoxElement box, Point origin,
        IReportExpressionContext context, DrawTextPrimitive part)
    {
        var primitives = new List<LayoutPrimitive>();
        RenderElement(box, origin, origin, primitives, context, Unit.Zero, null, out _, part);
        return primitives;
    }

    public Unit Measure(IBand band, IReportExpressionContext ctx) => MeasureAndPrepareMatrices(band, ctx, out _);

    public Unit MeasureAndPrepareMatrices(IBand band, IReportExpressionContext ctx, out MatrixPlans? matrixPlans)
    {
        _measuredText.Clear();
        _text.BeginBand();
        matrixPlans = null;
        // Mirror Render's height computation EXACTLY (both apply EffectiveBandHeight): the per-element bottom
        // comes from the shared EffectiveElementBottom, which resolves the SAME effective element + style as
        // RenderElement (property bindings → conditional formats → font/format). Keeping a single source of
        // truth means a binding/conditional that changes the measured height can't make Measure and Render
        // disagree — which, on the floor-less shrink path, would overlap or gap the next band.
        Unit contentExtent = Unit.Zero;
        bool allowShrink = band is DetailBand { CanShrink: true };
        foreach (var rawElement in band.Elements)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (rawElement is TablixElement tablix && tablix.IsMatrix())
            {
                matrixPlans ??= new MatrixPlans(ReferenceEqualityComparer.Instance);
            }
            var bottom = EffectiveElementBottom(rawElement, ctx, matrixPlans, out var shrinkSafe);
            allowShrink &= shrinkSafe;
            if (bottom > contentExtent)
            {
                contentExtent = bottom;
            }
        }
        return EffectiveBandHeight(band, contentExtent, allowShrink);
    }

    /// <summary>Resolves each of the element's per-property expression bindings against the current
    /// row context and overlays the results onto a copy. A binding whose expression fails to evaluate
    /// is skipped (the property keeps its static value) — a bad binding never breaks the render.</summary>
    internal ReportElement ApplyPropertyExpressions(ReportElement element, IReportExpressionContext ctx, bool measuring = false)
        => PropertyPathBinder.Evaluate(element, _evaluator, ctx, measuring);

    // Publishes a named element's rendered text so ReportItems!Name.Value resolves in later-rendered bands
    // (e.g. a page footer echoing a body text box). Unnamed elements are skipped.
    private static void RecordReportItem(ReportElement element, string value, IReportExpressionContext ctx)
    {
        if (!string.IsNullOrEmpty(element.Name))
        {
            ctx.SetReportItem(element.Name, value);
        }
    }

    /// <summary>Resolves the rows a data-bound element (chart, sparkline) iterates: the named
    /// data source when <paramref name="dataSetName"/> matches a registered source, otherwise
    /// the report's primary source (falling back to the first registered source).</summary>
    private IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> ResolveRows(string? dataSetName = null)
        => ResolveSourceName(dataSetName) is { } name ? _dataSources[name] : [];

    private (TablixElement Template, IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> Rows)
        ResolveTablix(TablixElement tablix, ReportElement original, IReportExpressionContext context)
    {
        if (!string.IsNullOrWhiteSpace(tablix.MasterRelation))
        {
            if (_masterMatrices is null) return (tablix, []);
            var rows = _masterMatrices.GetRows(original, context, out var childSource);
            return (tablix.DataSetName == childSource ? tablix : tablix with { DataSetName = childSource }, rows);
        }
        var sourceName = ResolveSourceName(tablix.DataSetName);
        var template = sourceName == tablix.DataSetName ? tablix : tablix with { DataSetName = sourceName };
        return (template, sourceName is null ? [] : _dataSources[sourceName]);
    }

    private void ObserveExpression(ReportElement element, IReportExpressionContext context, string? format = null)
    {
        if (_expressionTest?.Matches(element) != true || _expressionTest.TestsBarcode) return;
        if (_expressionTest.TestsMeasure && element is TablixElement matrix)
        {
            var (template, rows) = ResolveTablix(matrix, matrix, context);
            var relation = _masterMatrices?.RelationFor(matrix);
            _expressionTest.Observe(template, context, _evaluator, rows, relation?.ParentField,
                relation?.ParentSource, _namedStyles, _cancellationToken);
        }
        else
        {
            _expressionTest.Observe(element, context, _evaluator, null, null, null, _namedStyles, _cancellationToken, format);
        }
    }

    private TablixRenderer.MatrixPlan? GetMatrixPlan(ReportElement key, TablixElement template,
        IReadOnlyList<IReadOnlyList<KeyValuePair<string, object?>>> rows, IReportExpressionContext ctx, MatrixPlans? plans)
    {
        if (rows.Count == 0)
        {
            return null;
        }
        if (plans is not null && plans.TryGetValue(key, out var existing))
        {
            return existing;
        }
        var plan = new TablixRenderer.MatrixPlan(template, rows, _evaluator, _templates, ctx, _namedStyles, _cancellationToken);
        plans?.Add(key, plan);
        return plan;
    }

    private string? ResolveSourceName(string? dataSetName)
    {
        if (!string.IsNullOrEmpty(dataSetName) && _dataSources.ContainsKey(dataSetName))
        {
            return dataSetName;
        }
        if (_primarySource is not null && _dataSources.ContainsKey(_primarySource))
        {
            return _primarySource;
        }
        return _dataSources.Keys.FirstOrDefault();
    }

    // The effective Core style after applying any matching conditional formats. Carries Format (the
    // value-format spec), which the drawing-only TextStyle drops — so the textbox value can honour it.
    private Style ResolveEffectiveStyle(ReportElement element, IReportExpressionContext ctx)
        => StyleResolver.Resolve(element, _evaluator, ctx, _namedStyles, _styleCache);

    private static Unit MaxHeight(Unit current, Rectangle bounds, Point origin, Rectangle? growsTo)
    {
        var bottomRelative = (growsTo ?? bounds).Bottom - origin.Y;
        return bottomRelative > current ? bottomRelative : current;
    }
}
