using System.Collections.Concurrent;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Rendering;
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
    private readonly ExpressionEvaluator _evaluator;
    private readonly CancellationToken _cancellationToken;
    private readonly TemplateRenderer _templates;
    private readonly ITextMeasurer _measurer;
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
        MasterMatrixScope? masterMatrices = null, ExpressionTest? expressionTest = null)
    {
        _evaluator = evaluator;
        _cancellationToken = cancellationToken;
        _templates = templates;
        _measurer = measurer;
        _dataSources = dataSources ?? new Dictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>>();
        _primarySource = primarySource;
        _masterMatrices = masterMatrices;
        _expressionTest = expressionTest;
        _renderSubreport = renderSubreport;
        _mapTileResolver = mapTileResolver;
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
        return new BandLayout(WithBandBackground(band, origin, width, height, ctx, primitives), height);
    }

    internal IReadOnlyList<LayoutPrimitive> WithBandBackground(IBand band, Point origin, Unit width, Unit height,
        IReportExpressionContext context, IReadOnlyList<LayoutPrimitive> content)
    {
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

    /// <summary>True when the Tablix is a crosstab/matrix (a grouped row axis AND a grouped column axis), as
    /// opposed to a flat table — selects the slice renderer.</summary>
    internal static bool IsMatrix(TablixElement t)
        => t.RowGroups.Any(g => !string.IsNullOrWhiteSpace(g.GroupExpression))
           && t.ColumnGroups.Any(g => !string.IsNullOrWhiteSpace(g.GroupExpression));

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
        var widthBudget = IsMatrix(tablix) && tablix.MinColumnWidth > Unit.Zero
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
        if (IsMatrix(template))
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
                    startRow, maxHeight, startCol, out nextRow, out nextCol, out height);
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
                startRow, maxHeight, out _, out nextRow, out height);
        }
        // Same Style.Border the whole-table path draws in RenderElement, around each page slice / column tile, so a
        // bordered table keeps its outline once it starts paginating.
        var tileBounds = new Rectangle(bounds.X, bounds.Y, DrawnWidth(prims, bounds.X, widthBudget), height);
        EmitBorder(prims, ResolveEffectiveStyle(tablix, ctx).Border, tileBounds, tablix.Id);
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
        shrinkSafe = IsShrinkSafe(element);
        if (element is TextBoxElement tb && (tb.CanGrow || tb.CanShrink))
        {
            var effectiveStyle = ResolveEffectiveStyle(element, ctx);
            var style = BuildTextStyle(effectiveStyle);
            var text = ResolveTextBoxText(tb, ctx, effectiveStyle.Format);
            var size = _measurer.Measure(text, style, element.Bounds.Width);
            var h = element.Bounds.Height;
            if (tb.CanGrow && size.Height > h)
            {
                h = size.Height;
            }
            else if (tb.CanShrink && size.Height < h)
            {
                h = size.Height;
            }
            return element.Bounds.Y + h;
        }
        // A paginating Tablix (matrix OR flat) grows to its grid height; measure that true extent (not the
        // declared bounds) so the band's split decision fires and the table paginates by row. A table that fits
        // its declared bounds is unchanged (max below keeps the declared floor); KeepTogether Tablixes stay
        // atomic. Mirrors the height RenderElement grows the band to.
        if (CanPaginateTablix(element))
        {
            var tablix = (TablixElement)element;
            Unit gridHeight;
            if (IsMatrix(tablix))
            {
                var (template, rows) = ResolveTablix(tablix, rawElement, ctx);
                var plan = GetMatrixPlan(rawElement, template, rows, ctx, matrixPlans);
                gridHeight = plan?.GridHeight(tablix.Bounds.Height) ?? tablix.Bounds.Height;
            }
            else if (!_flatGridHeights.TryGetValue(rawElement, out gridHeight))
            {
                var (template, rows) = ResolveTablix(tablix, rawElement, ctx);
                if (template.HasCustomFlatRows && (rows.Count > 0 || string.IsNullOrEmpty(template.NoRowsMessage)))
                {
                    var flat = new FlatTablixTemplate(template);
                    gridHeight = flat.Columns == 0 ? Unit.Zero : Unit.FromMm(flat.PhysicalRows(rows.Count) * TablixRenderer.RowHeightMm);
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
        return visual with
        {
            Id = element.Id, Name = element.Name, Bounds = element.Bounds, Style = element.Style,
            Visible = element.Visible, ConditionalFormats = element.ConditionalFormats,
            Bookmark = element.Bookmark, DocumentMapLabel = element.DocumentMapLabel, Action = element.Action,
            ToggleItemId = element.ToggleItemId, InitiallyHidden = element.InitiallyHidden
        };
    }

    /// <summary>Renders a single element — and, for a container <see cref="RectangleElement"/>, its
    /// <see cref="RectangleElement.Children"/> recursively — at <paramref name="parentOffset"/>, appending the
    /// resulting primitives and returning the updated band height. Children are positioned RELATIVE to their
    /// rectangle (<paramref name="parentOffset"/> shifts to the rect's top-left for the nested call), while
    /// <paramref name="bandOrigin"/> stays fixed so a nested child still grows the band correctly. No clipping
    /// — children that overflow the rectangle overflow (parity with the legacy flattened behaviour).</summary>
    private Unit RenderElement(ReportElement rawElement, Point parentOffset, Point bandOrigin,
        List<LayoutPrimitive> primitives, IReportExpressionContext ctx, Unit actualHeight, MatrixPlans? matrixPlans, out bool shrinkSafe)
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
        shrinkSafe = IsShrinkSafe(element);
        var elementBounds = new Rectangle(
            parentOffset.X + element.Bounds.X,
            parentOffset.Y + element.Bounds.Y,
            element.Bounds.Width,
            element.Bounds.Height);

        var effectiveStyle = ResolveEffectiveStyle(element, ctx);
        ObserveExpression(rawElement, ctx, effectiveStyle.Format);
        var style = BuildTextStyle(effectiveStyle);

        // Style.BackgroundColor paints as a background fill behind the element (previously dropped everywhere
        // except Tablix cells). Emitted before the content so text/image draws on top; its bounds are
        // patched below if the element grows (CanGrow), so the fill always matches the final size.
        int bgIndex = -1;
        // BackgroundColor (start) → BackgroundGradientEndColor (end) along BackgroundGradient; BackgroundBrush centralises the
        // null-start fallback so an imported gradient without a BackgroundColor still paints.
        if (StyleResolver.BackgroundBrush(effectiveStyle) is { } bgBrush)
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
            var bgBytes = ResolveBackgroundBytes(bgImage, ctx);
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
                primitives.Add(EmitText(lbl.Text, elementBounds, style, lbl.Id));
                RecordReportItem(lbl, lbl.Text, ctx);
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, growsTo: null);
                break;

            case TextBoxElement tb:
                var resolved = ResolveTextBoxValue(tb, ctx, effectiveStyle.Format);
                var text = resolved.Text;
                var rendered = EmitText(text, elementBounds, style, tb.Id, tb.CanGrow, tb.CanShrink) with { SemanticValue = resolved.Value is string or char or bool or byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal or DateTime or DateTimeOffset or Guid ? resolved.Value : null };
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
                primitives.Add(EmitLine(line, elementBounds));
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case RectangleElement rect:
                // A uniform border strokes the rectangle itself, which keeps its rounded corners; per-side borders
                // become one line per visible side (square corners — a rounded outline cannot vary by side).
                bool uniformBorder = IsUniform(effectiveStyle.Border);
                primitives.Add(new DrawRectanglePrimitive
                {
                    Bounds = elementBounds,
                    SourceElementId = rect.Id,
                    Pen = uniformBorder ? PenStyle.FromBorderSide(effectiveStyle.Border!.Top) : null,
                    Fill = rect.FillColor is { } c ? new BrushStyle(c) : null,
                    CornerRadius = rect.CornerRadius,
                });
                if (!uniformBorder)
                {
                    EmitBorder(primitives, effectiveStyle.Border, elementBounds, rect.Id);
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                // The rect owns ONLY its fill for link/bookmark purposes — children below get their own.
                linkTo = primitives.Count;
                int clipFrom = primitives.Count;
                // Container: draw children ON TOP of the fill (z-order by construction), positioned
                // RELATIVE to this rectangle's top-left.
                foreach (var child in rect.Children)
                {
                    actualHeight = RenderElement(child, new Point(elementBounds.X, elementBounds.Y),
                                                 bandOrigin, primitives, ctx, actualHeight, matrixPlans, out _);
                }
                // Clip every child primitive to this rectangle so overflow is cut. For a rect nested in a
                // rect, intersect with the inner clip already set so the tighter of the two wins. The corner
                // radius rounds the clip for a DIRECT child; on a nested intersection the rounded-rect∩rect
                // shape is ill-defined, so fall back to a square clip (radius 0) — a minor visual edge.
                for (int i = clipFrom; i < primitives.Count; i++)
                {
                    var existing = primitives[i].ClipBounds;
                    var clip = existing is { } e ? IntersectRect(e, elementBounds) : elementBounds;
                    var radius = existing is null ? rect.CornerRadius : Unit.Zero;
                    primitives[i] = primitives[i] with { ClipBounds = clip, ClipCornerRadius = radius };
                }
                break;

            case EllipseElement ellipse:
                primitives.Add(new DrawEllipsePrimitive
                {
                    Bounds = elementBounds,
                    SourceElementId = ellipse.Id,
                    Pen = EllipsePen(effectiveStyle.Border),
                    Fill = ellipse.FillColor is { } cf ? new BrushStyle(cf) : null,
                });
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case ImageElement image:
                var bytes = ResolveImageBytes(image, ctx);
                if (bytes.Count > 0)
                {
                    primitives.Add(new DrawImagePrimitive
                    {
                        Bounds = elementBounds,
                        SourceElementId = image.Id,
                        Data = bytes,
                        Sizing = image.Sizing,
                    });
                }
                actualHeight = MaxHeight(actualHeight, elementBounds, bandOrigin, null);
                break;

            case BarcodeElement barcode:
                var bcValue = ResolveText(barcode.Expression, ctx);
                foreach (var p in BarcodeRenderer.Render(barcode, elementBounds, bcValue,
                                                         style.ForeColor, style, out _))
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
                var matrix = IsMatrix(template) ? GetMatrixPlan(rawElement, template, rows, ctx, matrixPlans) : null;
                var tablixPrims = TablixRenderer.Render(template, elementBounds, rows,
                                                        _evaluator, _templates, ctx, _namedStyles, out var tablixHeight, matrix);
                foreach (var p in tablixPrims)
                {
                    primitives.Add(p);
                }
                var tablixGrown = new Rectangle(elementBounds.X, elementBounds.Y, elementBounds.Width, tablixHeight);
                borderBounds = tablixGrown;
                actualHeight = MaxHeight(actualHeight, tablixGrown, bandOrigin, tablixGrown);
                break;

            case MapElement mapEl:
                foreach (var p in MapRenderer.Render(mapEl, elementBounds, ResolveRows(mapEl.DataSetName), _evaluator, ctx, _mapTileResolver))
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
            EmitBorder(primitives, effectiveStyle.Border, borderBounds, element.Id);
        }

        // Propagate the element's Action/Bookmark onto every primitive it just emitted, so
        // interactivity-aware exporters (HTML) can wrap them in clickable links / anchors.
        var linkTarget = ResolveLink(element, ctx);
        // A document-map label is literal text (it may carry {expr} placeholders) — render
        // it through the template engine only when it has any, never as a bare expression.
        var docMapLabel = string.IsNullOrWhiteSpace(element.DocumentMapLabel) ? null
            : TemplateRenderer.HasPlaceholders(element.DocumentMapLabel) ? _templates.Render(element.DocumentMapLabel, ctx)
            : element.DocumentMapLabel;
        // Bookmark wins as the anchor; a document-map entry without an explicit bookmark still
        // needs one to link to, so synthesise "dm-<id>".
        var bookmarkId = !string.IsNullOrWhiteSpace(element.Bookmark) ? "bm-" + element.Bookmark
            : docMapLabel is not null ? "dm-" + element.Id
            : null;
        if (linkTarget is not null || bookmarkId is not null || docMapLabel is not null)
        {
            // Scope to THIS element's own primitives — a container rect's children (appended after
            // linkTo during recursion) keep their own link/bookmark and never inherit the parent's.
            int linkEnd = linkTo < 0 ? primitives.Count : linkTo;
            for (int li = linkFrom; li < linkEnd; li++)
            {
                primitives[li] = primitives[li] with
                {
                    LinkTarget = linkTarget ?? primitives[li].LinkTarget,
                    BookmarkId = bookmarkId ?? primitives[li].BookmarkId,
                    DocMapLabel = docMapLabel ?? primitives[li].DocMapLabel,
                };
            }
        }

        return actualHeight;
    }

    /// <summary>Resolves the element's <c>Action</c> to a navigation target string: a hyperlink URL
    /// (its expression is evaluated in <paramref name="ctx"/>), <c>"#bm-&lt;id&gt;"</c> for a bookmark
    /// link, or a <c>?drillthrough=</c> query the host resolves. Null when there's no action.</summary>
    private string? ResolveLink(ReportElement element, IReportExpressionContext ctx)
    {
        if (element.Action is not { } a)
        {
            return null;
        }
        return a.Kind switch
        {
            ActionKind.Hyperlink when !string.IsNullOrWhiteSpace(a.Hyperlink) => ResolveText(a.Hyperlink, ctx),
            ActionKind.BookmarkLink when !string.IsNullOrWhiteSpace(a.BookmarkId) => "#bm-" + a.BookmarkId,
            ActionKind.DrillthroughReport when !string.IsNullOrWhiteSpace(a.DrillthroughReportName)
                => "?drillthrough=" + Uri.EscapeDataString(a.DrillthroughReportName!),
            _ => null,
        };
    }

    /// <summary>Estimates the height of a band without producing primitives — used for KeepTogether
    /// checks and page-fit pre-checks.</summary>
    public Unit Measure(IBand band, IReportExpressionContext ctx) => MeasureAndPrepareMatrices(band, ctx, out _);

    public Unit MeasureAndPrepareMatrices(IBand band, IReportExpressionContext ctx, out MatrixPlans? matrixPlans)
    {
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
            if (rawElement is TablixElement tablix && IsMatrix(tablix))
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
    {
        var result = element;
        foreach (var (path, expression) in element.PropertyExpressions)
        {
            if (measuring && Reporting.Metadata.ReportPropertyPath.Find(element.GetType(), path)?.Phase == Reporting.Metadata.ReportEvaluationPhase.Drawing)
            {
                continue;
            }
            object? raw;
            try
            {
                raw = _evaluator.Evaluate(expression, ctx);
            }
            catch (Exception ex) when (ex is ExpressionParseException or ExpressionEvaluationException)
            {
                continue; // graceful: a bad binding skips, keeping the static value — never breaks the render
            }
            result = PropertyPathBinder.Apply(result, path, raw, ctx.Culture);
        }
        return result;
    }

    private readonly ConcurrentDictionary<string, bool> _knownLiteral = new(StringComparer.Ordinal);

    private string ResolveText(string expression, IReportExpressionContext ctx, string? elementFormat = null)
    {
        // SSRS-style Format property: when the element carries a Format and the expression is a single
        // bare value — "{Fields.preco}" or a lone expression — with no inline ":format", evaluate it to a
        // typed value and apply that Format. This is why "{Fields.preco}" + Format "Moeda" now formats as
        // currency without needing the inline "{Fields.preco:C}". An inline format always wins.
        if (!string.IsNullOrEmpty(elementFormat))
        {
            var single = TemplateRenderer.TryGetSingleExpression(expression, out var inner) ? inner
                : !TemplateRenderer.HasPlaceholders(expression) && !_knownLiteral.ContainsKey(expression) ? expression
                : null;
            if (single is not null)
            {
                try
                {
                    var v = _evaluator.Evaluate(single, ctx);
                    return ValueFormatter.Format(v, elementFormat, ctx.Culture);
                }
                catch (ExpressionParseException)
                {
                    _knownLiteral[expression] = true;
                    return expression;
                }
            }
        }
        if (TemplateRenderer.HasPlaceholders(expression))
        {
            return _templates.Render(expression, ctx);
        }
        // Strings without any "{}" placeholder fall back to a literal label if they don't parse
        // as NCalc — this lets users write `.Text("Relatório de Vendas")` without quoting.
        if (_knownLiteral.TryGetValue(expression, out _))
        {
            return expression;
        }
        try
        {
            var value = _evaluator.Evaluate(expression, ctx);
            return value is null ? string.Empty : Convert.ToString(value, ctx.Culture) ?? string.Empty;
        }
        catch (ExpressionParseException)
        {
            _knownLiteral[expression] = true;
            return expression;
        }
    }

    /// <summary>Resolves a TextBox's display text. Multi-run (RDL F1.8): resolve each run's value and
    /// concatenate, drawn with the TextBox's Style (per-run style/action round-trips in the model but the
    /// mixed-font drawing path is a follow-up — single-style for now). Format's single-expression shortcut
    /// doesn't apply to a concatenation, so runs resolve without it. Empty runs → the legacy single
    /// <see cref="TextBoxElement.Expression"/> path. Used by both render and <see cref="Measure"/> so the two
    /// never diverge (a divergence would crash on / mis-measure a multi-run textbox).</summary>
    private string ResolveTextBoxText(TextBoxElement tb, IReportExpressionContext ctx, string? elementFormat)
        => tb.TextRuns.Count > 0
            ? string.Concat(tb.TextRuns.Select(r => ResolveText(r.Value, ctx)))
            : ResolveText(tb.Expression, ctx, elementFormat);

    private (string Text, object? Value) ResolveTextBoxValue(TextBoxElement box, IReportExpressionContext ctx, string? format)
    {
        if (box.TextRuns.Count > 0) return (ResolveTextBoxText(box, ctx, format), null);
        var expression = box.Expression;
        if (TemplateRenderer.TryGetSingleValue(expression, out var single, out var inlineFormat))
        {
            var value = _evaluator.Evaluate(single, ctx);
            return (ValueFormatter.Format(value, inlineFormat ?? format, ctx.Culture), value);
        }
        if (!TemplateRenderer.HasPlaceholders(expression))
        {
            try
            {
                var value = _evaluator.Evaluate(expression, ctx);
                return (ValueFormatter.Format(value, format, ctx.Culture), value);
            }
            catch (ExpressionParseException) { return (expression, expression); }
        }
        return (ResolveTextBoxText(box, ctx, format), null);
    }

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
        if (_expressionTest?.Matches(element) != true) return;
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

    private DrawTextPrimitive EmitText(string text, Rectangle bounds, TextStyle style, string? id, bool canGrow = false, bool canShrink = false)
    {
        Rectangle actualBounds = bounds;
        if (canGrow || canShrink)
        {
            var size = _measurer.Measure(text, style, bounds.Width);
            var newHeight = bounds.Height;
            if (canGrow && size.Height > bounds.Height)
            {
                newHeight = size.Height;
            }
            else if (canShrink && size.Height < bounds.Height)
            {
                newHeight = size.Height;
            }
            actualBounds = new Rectangle(bounds.X, bounds.Y, bounds.Width, newHeight);
        }
        return new DrawTextPrimitive
        {
            Bounds = actualBounds,
            Text = text,
            Style = style,
            SourceElementId = id,
        };
    }

    private static DrawLinePrimitive EmitLine(LineElement line, Rectangle bounds)
    {
        var pen = new PenStyle(line.Pen.Color, line.Pen.Thickness, line.Pen.Style);
        var (from, to) = line.Direction switch
        {
            LineDirection.Horizontal =>
                (new Point(bounds.X, bounds.Y + bounds.Height / 2), new Point(bounds.Right, bounds.Y + bounds.Height / 2)),
            LineDirection.Vertical =>
                (new Point(bounds.X + bounds.Width / 2, bounds.Y), new Point(bounds.X + bounds.Width / 2, bounds.Bottom)),
            LineDirection.BottomLeftToTopRight =>
                (new Point(bounds.X, bounds.Bottom), new Point(bounds.Right, bounds.Y)),
            _ =>
                (new Point(bounds.X, bounds.Y), new Point(bounds.Right, bounds.Bottom)),
        };
        return new DrawLinePrimitive
        {
            Bounds = bounds,
            From = from,
            To = to,
            Pen = pen,
            SourceElementId = line.Id,
        };
    }

    private static bool IsUniform(Border? border)
        => border is not null && border.Top.IsVisible
           && border.Left == border.Top && border.Right == border.Top && border.Bottom == border.Top;

    // An ellipse has no sides; the first visible one stands for the outline, so a border set only on the bottom
    // still draws instead of being ignored because the top happened to be empty.
    private static PenStyle? EllipsePen(Border? border)
        => border is null ? null
            : PenStyle.FromBorderSide(border.Top) ?? PenStyle.FromBorderSide(border.Right)
              ?? PenStyle.FromBorderSide(border.Bottom) ?? PenStyle.FromBorderSide(border.Left);

    /// <summary>Emits <paramref name="border"/> around <paramref name="bounds"/>: a single stroked rectangle when the
    /// four sides are identical, otherwise one line per visible side (top, right, bottom, left).</summary>
    internal static void EmitBorder(List<LayoutPrimitive> primitives, Border? border, Rectangle bounds, string elementId)
    {
        if (border is null)
        {
            return;
        }
        if (IsUniform(border))
        {
            primitives.Add(new DrawRectanglePrimitive
            {
                Bounds = bounds,
                SourceElementId = elementId,
                Pen = PenStyle.FromBorderSide(border.Top),
            });
            return;
        }
        Point topLeft = new(bounds.X, bounds.Y), topRight = new(bounds.Right, bounds.Y);
        Point bottomLeft = new(bounds.X, bounds.Bottom), bottomRight = new(bounds.Right, bounds.Bottom);
        AddSide(border.Top, topLeft, topRight);
        AddSide(border.Right, topRight, bottomRight);
        AddSide(border.Bottom, bottomLeft, bottomRight);
        AddSide(border.Left, topLeft, bottomLeft);

        void AddSide(BorderSide side, Point from, Point to)
        {
            if (PenStyle.FromBorderSide(side) is not { } pen)
            {
                return;
            }
            primitives.Add(new DrawLinePrimitive
            {
                Bounds = new Rectangle(from.X, from.Y, to.X - from.X, to.Y - from.Y),
                From = from,
                To = to,
                Pen = pen,
                SourceElementId = elementId,
            });
        }
    }

    // The effective Core style after applying any matching conditional formats. Carries Format (the
    // value-format spec), which the drawing-only TextStyle drops — so the textbox value can honour it.
    private Style ResolveEffectiveStyle(ReportElement element, IReportExpressionContext ctx)
        => StyleResolver.Resolve(element, _evaluator, ctx, _namedStyles);

    private static TextStyle BuildTextStyle(Style style)
        => new(
            style.Font ?? Font.Default,
            style.ForeColor ?? Color.Black,
            style.HorizontalAlignment,
            style.VerticalAlignment,
            style.WordWrap,
            style.Padding ?? Thickness.Zero);

    private static Unit MaxHeight(Unit current, Rectangle bounds, Point origin, Rectangle? growsTo)
    {
        var bottomRelative = (growsTo ?? bounds).Bottom - origin.Y;
        return bottomRelative > current ? bottomRelative : current;
    }

    /// <summary>Axis-aligned intersection of two rectangles (empty when they don't overlap). Used to combine a
    /// nested container's clip with its parent's so the tighter bound wins.</summary>
    private static Rectangle IntersectRect(Rectangle a, Rectangle b)
    {
        var x = a.X > b.X ? a.X : b.X;
        var y = a.Y > b.Y ? a.Y : b.Y;
        var right = a.Right < b.Right ? a.Right : b.Right;
        var bottom = a.Bottom < b.Bottom ? a.Bottom : b.Bottom;
        return new Rectangle(x, y, right > x ? right - x : Unit.Zero, bottom > y ? bottom - y : Unit.Zero);
    }

    // A Style.BackgroundImage (phase B = External) resolves like an Image element: a per-row expression
    // (yielding bytes or a path) takes precedence, otherwise a static file/URL path.
    private EquatableArray<byte> ResolveBackgroundBytes(Reporting.Styling.BackgroundImage bg, IReportExpressionContext ctx)
        => bg.IsExpression ? ResolveExpression(bg.Expression, ctx) : LoadFile(bg.Path);

    private EquatableArray<byte> ResolveImageBytes(ImageElement image, IReportExpressionContext ctx)
    {
        return image.Source switch
        {
            ImageSourceKind.Inline => image.InlineData,
            ImageSourceKind.Path => LoadFile(image.Path),
            ImageSourceKind.Expression => ResolveExpression(image.Expression, ctx),
            _ => EquatableArray<byte>.Empty,
        };
    }

    private static EquatableArray<byte> LoadFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return EquatableArray<byte>.Empty;
        }
        return new EquatableArray<byte>(File.ReadAllBytes(path));
    }

    private EquatableArray<byte> ResolveExpression(string? expr, IReportExpressionContext ctx)
    {
        if (string.IsNullOrWhiteSpace(expr))
        {
            return EquatableArray<byte>.Empty;
        }
        var value = _evaluator.Evaluate(expr, ctx);
        return value switch
        {
            byte[] bytes => new EquatableArray<byte>(bytes),
            string path when File.Exists(path) => new EquatableArray<byte>(File.ReadAllBytes(path)),
            _ => EquatableArray<byte>.Empty,
        };
    }
}
