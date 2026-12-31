using Reporting.Designer.Blazor.Features.Elements.Text;
using Reporting.Designer.Blazor.Features.Elements;
using Reporting.Components;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Reflection;
using Reporting.Common;
using Reporting.Designer.Blazor.Services;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>
/// Mutable wrapper around a <see cref="ReportElement"/>. The canvas binds to these and
/// the property grid edits them. <see cref="ToElement"/> materializes back to the immutable
/// model when serializing or paginating.
/// </summary>
public sealed partial class ElementViewModel : Notifying
{
    internal ElementCommonState Common { get; } = new();
    internal ElementBindings Bindings { get; } = new();
    private readonly ElementNavigation _navigation = new();
    internal ElementTextContent Content { get; } = new();
    private readonly ElementAppearance _appearance = new();

    public ElementViewModel(DesignerElementKind kind, string id)
    {
        Kind = kind;
        Id = id;
        Common.Changed += RaiseChanged;
        Bindings.Changed += RaiseChanged;
        _navigation.Changed += RaiseChanged;
        Content.Changed += RaiseChanged;
        _appearance.Changed += RaiseChanged;
    }

    public string Id { get; }
    public DesignerElementKind Kind { get; }

    private ReportComponentAttribute? ComponentMetadata => Kind == DesignerElementKind.External
        ? _sourceElement?.GetType().GetCustomAttribute<ReportComponentAttribute>() : null;

    public string KindLabel => Kind == DesignerElementKind.External
        ? ComponentMetadata?.Label ?? _sourceElement?.GetType().Name ?? "Component" : Kind.ToString();

    public Type? ExternalComponentType => Kind == DesignerElementKind.External ? _sourceElement?.GetType() : null;

    public string ToolboxIcon => Kind == DesignerElementKind.External
        ? ComponentMetadata?.Icon ?? "box" : ToolboxCatalog.For(Kind).Icon;

    private static readonly ConcurrentDictionary<DesignerElementKind, bool> TextStyledCache = new();

    /// <summary>True when this element's type renders text — i.e. carries <see cref="TextStyledAttribute"/>
    /// (Label/TextBox/Barcode, and anything derived from them). Drives the "Data" section in the property
    /// grid from METADATA instead of a hard-coded kind list, so a new text-derived element opts in
    /// automatically just by inheriting the attribute. Cached per kind.</summary>
    public bool IsTextStyled => Kind == DesignerElementKind.External
        ? _sourceElement?.GetType().IsDefined(typeof(TextStyledAttribute), true) == true
        : TextStyledCache.GetOrAdd(Kind,
        _ => ToElement().GetType().GetCustomAttribute<TextStyledAttribute>(inherit: true) is not null);

    /// <summary>For advanced elements that don't have a dedicated editor yet (Tablix, Gauge,
    /// DataBar, Sparkline, Indicator, Map), the original domain element loaded from the report.
    /// <see cref="ToElement"/> re-emits it with the current bounds, so the element round-trips
    /// losslessly through the designer and can still be moved/resized.</summary>
    private ReportElement? _sourceElement;

    /// <summary>Children of a container <see cref="DesignerElementKind.Rectangle"/>, materialised as real
    /// child view models (recursively) so the Designer can show, select and edit them — not merely round-trip
    /// them. <see cref="ToElement"/> rebuilds <c>RectangleElement.Children</c> from these. Opaque/advanced
    /// children (Tablix/Subreport/nested Rectangle) survive losslessly because each child VM uses the same
    /// <see cref="FromElement"/>/<see cref="ToElement"/> path (including <see cref="_sourceElement"/> for
    /// opaque kinds), so a load→edit→save cycle never degrades a nested Tablix into a TextBox.</summary>
    public ObservableCollection<ElementViewModel> Children { get; } = new();

    /// <summary>The container Rectangle VM that owns this element when it is a nested child, else null. Lets
    /// the canvas/outline/property-grid treat a child distinctly (coordinates relative to the parent,
    /// delete-from-parent). A back-reference only — never serialised; set when the child is materialised in
    /// <see cref="LoadFrom"/> or cloned.</summary>
    internal ElementViewModel? ParentElement { get; private set; }

    /// <summary>Adds <paramref name="child"/> as a container child: sets the parent back-reference and chains
    /// the child's <c>Changed</c> into this VM's, so editing a nested element bubbles up to the band → report
    /// and the canvas/outline re-render (children don't go through <c>BandViewModel.AddElement</c>, which is
    /// what wires that for top-level elements).</summary>
    internal void AttachChild(ElementViewModel child, int? index = null)
    {
        child.ParentElement = this;
        child.Changed += RaiseChanged;
        Children.Insert(index.HasValue ? Math.Clamp(index.Value, 0, Children.Count) : Children.Count, child);
        if (index.HasValue)
            RaiseChanged();
    }

    /// <summary>Removes a container child (outline delete), unsubscribing its change bubbling and raising a
    /// change so the canvas drops it.</summary>
    public void RemoveChild(ElementViewModel child)
    {
        if (Children.Remove(child))
        {
            child.Changed -= RaiseChanged;
            child.ParentElement = null;
            RaiseChanged();
        }
    }

    private void DetachAllChildren()
    {
        foreach (var child in Children)
        {
            child.Changed -= RaiseChanged;
            child.ParentElement = null;
        }
        Children.Clear();
    }
    /// <summary>True for kinds rendered as an opaque placeholder — their full domain element is
    /// preserved in <see cref="_sourceElement"/> and re-emitted verbatim by <see cref="ToElement"/>.
    /// Tablix/Gauge/DataBar/Sparkline/Indicator/Map have dedicated PropertyGrid editors;
    /// Subreport/Code are preserved round-trip-only (no editor yet) so loading + re-saving a
    /// report that contains them never degrades them into a TextBox.</summary>
    internal static bool IsOpaqueAdvanced(DesignerElementKind kind) => kind
        is DesignerElementKind.Tablix or DesignerElementKind.Gauge or DesignerElementKind.DataBar
        or DesignerElementKind.Sparkline or DesignerElementKind.Indicator or DesignerElementKind.Map
        or DesignerElementKind.Subreport or DesignerElementKind.External;

    public string? Name { get => Common.Name; set => Common.Name = value; }

    public string Text { get => Content.Text; set => Content.Text = value; }

    public string Expression { get => Content.Expression; set => Content.Expression = value; }

    public Unit X { get => Common.X; set => Common.X = value; }
    public Unit Y { get => Common.Y; set => Common.Y = value; }
    public Unit Width { get => Common.Width; set => Common.Width = value; }
    public Unit Height { get => Common.Height; set => Common.Height = value; }

    /// <summary>The local declaration, including explicit defaults and partial font or border edits.</summary>
    public Style LocalStyle { get => _appearance.ToStyle(); set => _appearance.LoadFrom(value); }

    public bool IsBold { get => _appearance.IsBold; set => _appearance.IsBold = value; }
    public bool IsItalic { get => _appearance.IsItalic; set => _appearance.IsItalic = value; }
    public bool IsUnderline { get => _appearance.IsUnderline; set => _appearance.IsUnderline = value; }
    public bool IsStrikethrough { get => _appearance.IsStrikethrough; set => _appearance.IsStrikethrough = value; }
    public string FontFamily { get => _appearance.FontFamily; set => _appearance.FontFamily = value; }
    public double FontSize { get => _appearance.FontSize; set => _appearance.FontSize = value; }

    internal bool HasBackgroundImage => _appearance.HasBackgroundImage;
    internal bool IsFontInherited => _appearance.IsFontInherited;
    internal bool IsForeColorInherited => _appearance.IsForeColorInherited;
    public Color ForeColor { get => _appearance.ForeColor; set => _appearance.ForeColor = value; }

    private Color? _fillColor;
    public Color? FillColor { get => _fillColor; set => Set(ref _fillColor, value); }

    /// <summary>Background colour of the text/data element (<see cref="Style.BackgroundColor"/>) — the gradient start.</summary>
    public Color? BackgroundColor { get => _appearance.BackgroundColor; set => _appearance.BackgroundColor = value; }
    /// <summary>Gradient end colour (<see cref="Style.BackgroundGradientEndColor"/>); blends from <see cref="BackgroundColor"/>.</summary>
    public Color? BackgroundGradientEndColor { get => _appearance.BackgroundGradientEndColor; set => _appearance.BackgroundGradientEndColor = value; }
    public int BackgroundGradientAngle { get => _appearance.BackgroundGradientAngle; set => _appearance.BackgroundGradientAngle = value; }
    /// <summary>Background gradient direction (<see cref="Style.BackgroundGradient"/>); None = solid fill.</summary>
    public BackgroundGradientType BackgroundGradient { get => _appearance.BackgroundGradient; set => _appearance.BackgroundGradient = value; }
    /// <summary>Named style this element inherits as a base (<see cref="Style.BasedOn"/>). Preserved across edits
    /// even without a dedicated editor, so editing other properties doesn't drop it.</summary>
    public string? BasedOn { get => _appearance.BasedOn; set => _appearance.BasedOn = value; }
    public HorizontalAlignment HorizontalAlignment { get => _appearance.HorizontalAlignment; set => _appearance.HorizontalAlignment = value; }
    public VerticalAlignment VerticalAlignment { get => _appearance.VerticalAlignment; set => _appearance.VerticalAlignment = value; }
    public bool WordWrap { get => _appearance.WordWrap; set => _appearance.WordWrap = value; }
    public Thickness? Padding { get => _appearance.Padding; set => _appearance.Padding = value; }

    public bool IsSelected { get => Common.IsSelected; set => Common.IsSelected = value; }
    public bool IsVisible { get => Common.IsVisible; set => Common.IsVisible = value; }

    private double _cornerRadiusMm;
    /// <summary>Rounded-corner radius in millimetres for a <see cref="DesignerElementKind.Rectangle"/>.</summary>
    public double CornerRadiusMm { get => _cornerRadiusMm; set => Set(ref _cornerRadiusMm, value); }

    public bool CanGrow { get => Content.CanGrow; set => Content.CanGrow = value; }

    public bool CanShrink { get => Content.CanShrink; set => Content.CanShrink = value; }

    private bool _keepTogether = true;
    public bool KeepTogether { get => _keepTogether; set => Set(ref _keepTogether, value); }

    /// <summary>When true, drag/resize gestures are ignored by the JS interop. Useful to
    /// freeze decorative chrome (logos, watermarks, footer notes) so the data layout below
    /// can be edited without bumping them.</summary>
    public bool IsLocked { get => Common.IsLocked; set => Common.IsLocked = value; }

    /// <summary>Default format string for the rendered value (e.g. <c>"C"</c>, <c>"N2"</c>,
    /// <c>"dd/MM/yyyy"</c>). Persisted into <see cref="Style.Format"/>.</summary>
    public string? Format { get => _appearance.Format; set => _appearance.Format = value; }
    /// <summary>Box border (uniform; per-side borders go through <see cref="Border"/>).</summary>
    public Border? Border { get => _appearance.Border; set => _appearance.Border = value; }

    private byte[]? _inlineImageData;
    /// <summary>Inline image bytes when <see cref="Kind"/> is <see cref="DesignerElementKind.Image"/>.
    /// Persisted in <see cref="ImageElement.InlineData"/>.</summary>
    public byte[]? InlineImageData { get => _inlineImageData; set => Set(ref _inlineImageData, value); }

    /// <summary>RDL <c>&lt;Bookmark&gt;</c>: navigation anchor used by other elements'
    /// <see cref="Action"/> with <see cref="ActionKind.BookmarkLink"/>. Round-trips through
    /// .repx. Empty / whitespace strings are treated as "no bookmark" by the renderer.</summary>
    public string? Bookmark { get => _navigation.Bookmark; set => _navigation.Bookmark = value; }
    /// <summary>RDL <c>&lt;Label&gt;</c> (DocumentMap label). When non-null, the element
    /// contributes an entry to the document map / outline panel shown by interactive viewers.</summary>
    public string? DocumentMapLabel { get => _navigation.DocumentMapLabel; set => _navigation.DocumentMapLabel = value; }
    /// <summary>RDL <c>&lt;ToggleItem&gt;</c>: bookmark of the element that toggles THIS
    /// element's visibility (drill-down). When set, the linked element renders an expand
    /// chevron in interactive viewers.</summary>
    public string? ToggleItemId { get => _navigation.ToggleItemId; set => _navigation.ToggleItemId = value; }
    /// <summary>RDL <c>&lt;Hidden&gt;</c>: when paired with <see cref="ToggleItemId"/>, the
    /// element starts collapsed; the user expands it via the toggle chevron.</summary>
    public bool InitiallyHidden { get => _navigation.InitiallyHidden; set => _navigation.InitiallyHidden = value; }
    /// <summary>Discriminator selecting which action variant is active. Combined with
    /// <see cref="HasAction"/> to decide whether to emit an action child at serialize time.</summary>
    public ActionKind ActionKind { get => _navigation.ActionKind; set => _navigation.ActionKind = value; }
    /// <summary>Master toggle: when false, the element has no action regardless of the
    /// other action-related fields. Drives the PropertyGrid checkbox / icon.</summary>
    public bool HasAction { get => _navigation.HasAction; set => _navigation.HasAction = value; }
    /// <summary>URL or expression-producing-URL when <see cref="ActionKind"/> is
    /// <see cref="ActionKind.Hyperlink"/>.</summary>
    public string? Hyperlink { get => _navigation.Hyperlink; set => _navigation.Hyperlink = value; }
    /// <summary>Target bookmark id when <see cref="ActionKind"/> is
    /// <see cref="ActionKind.BookmarkLink"/>.</summary>
    public string? BookmarkLinkId { get => _navigation.BookmarkLinkId; set => _navigation.BookmarkLinkId = value; }
    /// <summary>Target report name when <see cref="ActionKind"/> is
    /// <see cref="ActionKind.DrillthroughReport"/>. Resolution is host-mediated — the
    /// viewer raises an event with this name; the host opens the matching .repx.</summary>
    public string? DrillthroughReportName { get => _navigation.DrillthroughReportName; set => _navigation.DrillthroughReportName = value; }

    /// <summary>Drillthrough parameters — order-preserved. Mutated through the
    /// PropertyGrid Action editor; round-trips through .repx.</summary>
    public ObservableCollection<DrillthroughParameterRule> DrillthroughParameters => _navigation.DrillthroughParameters;

    private BarcodeSymbology _symbology = BarcodeSymbology.Code128;
    /// <summary>Barcode symbology (Code128, EAN-13, ITF, …). Applies when
    /// <see cref="Kind"/> is <see cref="DesignerElementKind.Barcode"/>. When the kind is
    /// <see cref="DesignerElementKind.QrCode"/> this field is forced to
    /// <see cref="BarcodeSymbology.QrCode"/> at <see cref="ToElement"/> time, so
    /// editing it on a QR element has no effect (the PropertyGrid hides the picker).</summary>
    public BarcodeSymbology Symbology
    {
        get => _symbology;
        set
        {
            if (_symbology == value) return;
            bool changeDefaults = value == BarcodeSymbology.Pdf417 || _symbology == BarcodeSymbology.Pdf417;
            Set(ref _symbology, value);
            if (changeDefaults)
            {
                QuietZoneModules = value == BarcodeSymbology.Pdf417 ? 2 : 1;
                BarcodeShowText = value != BarcodeSymbology.Pdf417;
            }
        }
    }

    private BarcodeMatrixShape _matrixShape = BarcodeMatrixShape.Auto;
    public BarcodeMatrixShape MatrixShape { get => _matrixShape; set => Set(ref _matrixShape, value); }

    private int _matrixColumns = 0;
    public int MatrixColumns { get => _matrixColumns; set => Set(ref _matrixColumns, value); }

    private int _matrixRows = 0;
    public int MatrixRows { get => _matrixRows; set => Set(ref _matrixRows, value); }

    private int _pdf417Rows = 0;
    public int Pdf417Rows { get => _pdf417Rows; set => Set(ref _pdf417Rows, value); }

    private int _pdf417Columns = 0;
    public int Pdf417Columns { get => _pdf417Columns; set => Set(ref _pdf417Columns, value); }

    private int _pdf417RowHeight = 3;
    public int Pdf417RowHeight { get => _pdf417RowHeight; set => Set(ref _pdf417RowHeight, value); }

    private int _pdf417ErrorCorrection = -1;
    public int Pdf417ErrorCorrection { get => _pdf417ErrorCorrection; set => Set(ref _pdf417ErrorCorrection, value); }

    private BarcodeCompaction _pdf417Compaction = BarcodeCompaction.Auto;
    public BarcodeCompaction Pdf417Compaction { get => _pdf417Compaction; set => Set(ref _pdf417Compaction, value); }

    private BarcodeInputMode _inputMode = BarcodeInputMode.Text;
    public BarcodeInputMode InputMode { get => _inputMode; set => Set(ref _inputMode, value); }

    private int _quietZoneModules = 1;
    public int QuietZoneModules { get => _quietZoneModules; set => Set(ref _quietZoneModules, value); }

    private BarcodeTextEncoding _textEncoding = BarcodeTextEncoding.Utf8;
    public BarcodeTextEncoding TextEncoding { get => _textEncoding; set => Set(ref _textEncoding, value); }

    private Gs1Definition? _gs1;
    /// <summary>Optional GS1 data settings.</summary>
    public Gs1Definition? Gs1 { get => _gs1; set => Set(ref _gs1, value); }

    private QrEccLevel _qrEcc = QrEccLevel.Medium;
    /// <summary>QR error-correction level. Higher = bigger symbol, more damage tolerance.
    /// Only meaningful when <see cref="Kind"/> is <see cref="DesignerElementKind.QrCode"/>.</summary>
    public QrEccLevel QrEcc { get => _qrEcc; set => Set(ref _qrEcc, value); }

    private bool _barcodeShowText = true;
    /// <summary>Whether a 1D barcode prints the human-readable text strip below the bars.
    /// Ignored for QR (which never has one). Barcode kind only.</summary>
    public bool BarcodeShowText { get => _barcodeShowText; set => Set(ref _barcodeShowText, value); }

    // ── Line (DesignerElementKind.Line) ─────────────────────────────────────────

    private ElementLine? _line;
    internal ElementLine Line => _line ??= new ElementLine(RaiseChanged);

    /// <summary>Line orientation (horizontal / vertical / diagonal). Applies when
    /// <see cref="Kind"/> is <see cref="DesignerElementKind.Line"/>.</summary>
    public LineDirection LineDir { get => Line.Direction; set => Line.Direction = value; }

    // ── Image (DesignerElementKind.Image) ───────────────────────────────────────

    private ImageSizing _imageSizing = ImageSizing.Fit;
    /// <summary>How the image fits its bounds (Fit / Fill / Stretch / Native). Image kind only.</summary>
    public ImageSizing ImageSizing { get => _imageSizing; set => Set(ref _imageSizing, value); }

    private string? _imagePath;
    /// <summary>File path or URL of the image when it is not embedded inline. Image kind only.</summary>
    public string? ImagePath { get => _imagePath; set => Set(ref _imagePath, value); }

    private string? _imageExpression;
    /// <summary>Expression that yields the image path/bytes per row (data-bound image). Image kind only.</summary>
    public string? ImageExpression { get => _imageExpression; set => Set(ref _imageExpression, value); }

    // ── Chart (DesignerElementKind.Chart) ───────────────────────────────────────

    private ChartKind _chartKind = ChartKind.Bar;
    /// <summary>Chart type (bar/line/pie). Applies when <see cref="Kind"/> is
    /// <see cref="DesignerElementKind.Chart"/>.</summary>
    public ChartKind ChartKind { get => _chartKind; set => Set(ref _chartKind, value); }

    private string _chartTitle = string.Empty;
    public string ChartTitle { get => _chartTitle; set => Set(ref _chartTitle, value); }

    private bool _showLegend = true;
    private string? _categoryAxisTitle;
    public string? CategoryAxisTitle { get => _categoryAxisTitle; set => Set(ref _categoryAxisTitle, value); }
    private string? _valueAxisTitle;
    public string? ValueAxisTitle { get => _valueAxisTitle; set => Set(ref _valueAxisTitle, value); }
    public bool ShowLegend { get => _showLegend; set => Set(ref _showLegend, value); }

    /// <summary>Chart series. Each row contributes category/value points; round-trips through
    /// <see cref="ChartElement.Series"/>.</summary>
    public ObservableCollection<ChartSeriesRule> ChartSeries { get; } = new();

    // ── Opaque-advanced editors ─────────────────────────────────────────────────
    // DataBar / Sparkline / Map are edited directly on the preserved domain element
    // (_sourceElement); the opaque ToElement path re-emits it with the current bounds. This keeps
    // a single source of truth and avoids duplicating every field on the view model.

    private T? Src<T>() where T : ReportElement => _sourceElement as T;

    private void Mutate<T>(Func<T, T> mutate) where T : ReportElement, new()
    {
        _sourceElement = mutate(_sourceElement as T ?? new T());
        RaiseChanged();
    }

    public string DataBarValue { get => Src<DataBarElement>()?.ValueExpression ?? "0"; set => Mutate<DataBarElement>(e => e with { ValueExpression = value }); }
    public string DataBarMin { get => Src<DataBarElement>()?.MinimumExpression ?? "0"; set => Mutate<DataBarElement>(e => e with { MinimumExpression = value }); }
    public string DataBarMax { get => Src<DataBarElement>()?.MaximumExpression ?? "100"; set => Mutate<DataBarElement>(e => e with { MaximumExpression = value }); }
    public string DataBarFill { get => Src<DataBarElement>()?.FillColor ?? "#C2410C"; set => Mutate<DataBarElement>(e => e with { FillColor = value }); }

    public SparklineKind SparkKind { get => Src<SparklineElement>()?.Kind ?? SparklineKind.Line; set => Mutate<SparklineElement>(e => e with { Kind = value }); }
    public string SparkValue { get => Src<SparklineElement>()?.ValueExpression ?? "Fields.Value"; set => Mutate<SparklineElement>(e => e with { ValueExpression = value }); }
    public string SparkCategory { get => Src<SparklineElement>()?.CategoryExpression ?? string.Empty; set => Mutate<SparklineElement>(e => e with { CategoryExpression = string.IsNullOrWhiteSpace(value) ? null : value }); }
    public string SparkDataSet { get => Src<SparklineElement>()?.DataSetName ?? string.Empty; set => Mutate<SparklineElement>(e => e with { DataSetName = string.IsNullOrWhiteSpace(value) ? null : value }); }

    public string MapLatitude { get => Src<MapElement>()?.LatitudeExpression ?? string.Empty; set => Mutate<MapElement>(e => e with { LatitudeExpression = string.IsNullOrWhiteSpace(value) ? null : value }); }
    public string MapLongitude { get => Src<MapElement>()?.LongitudeExpression ?? string.Empty; set => Mutate<MapElement>(e => e with { LongitudeExpression = string.IsNullOrWhiteSpace(value) ? null : value }); }
    public string MapDataSet { get => Src<MapElement>()?.DataSetName ?? string.Empty; set => Mutate<MapElement>(e => e with { DataSetName = string.IsNullOrWhiteSpace(value) ? null : value }); }
    /// <summary>Draws the lat/long graticule behind the data (maps to <see cref="MapElement.ShowGraticule"/>).</summary>
    public bool MapGraticule { get => Src<MapElement>()?.ShowGraticule ?? false; set => Mutate<MapElement>(e => e with { ShowGraticule = value }); }
    /// <summary>Named built-in shape set, e.g. "brazil"/"south-america" (<see cref="MapElement.ShapeSet"/>).</summary>
    public string MapShapeSet { get => Src<MapElement>()?.ShapeSet ?? string.Empty; set => Mutate<MapElement>(e => e with { ShapeSet = string.IsNullOrWhiteSpace(value) ? null : value }); }
    /// <summary>Inline GeoJSON vector basemap (<see cref="MapElement.ShapesGeoJson"/>); takes precedence over the shape set.</summary>
    public string MapShapesGeoJson { get => Src<MapElement>()?.ShapesGeoJson ?? string.Empty; set => Mutate<MapElement>(e => e with { ShapesGeoJson = string.IsNullOrWhiteSpace(value) ? null : value }); }
    /// <summary>Polygon fill colour for shapes (<see cref="MapElement.ShapeFill"/>).</summary>
    public string MapShapeFill { get => Src<MapElement>()?.ShapeFill ?? "#E8EDE4"; set => Mutate<MapElement>(e => e with { ShapeFill = string.IsNullOrWhiteSpace(value) ? "#E8EDE4" : value }); }
    /// <summary>Shape outline / graticule stroke colour (<see cref="MapElement.ShapeStroke"/>).</summary>
    public string MapShapeStroke { get => Src<MapElement>()?.ShapeStroke ?? "#9CA3AF"; set => Mutate<MapElement>(e => e with { ShapeStroke = string.IsNullOrWhiteSpace(value) ? "#9CA3AF" : value }); }
    /// <summary>Tile/basemap provider name (<see cref="MapElement.Basemap"/>) — consumed by the online tile layer.</summary>
    public string MapBasemap { get => Src<MapElement>()?.Basemap ?? string.Empty; set => Mutate<MapElement>(e => e with { Basemap = string.IsNullOrWhiteSpace(value) ? null : value }); }

    // Code (custom C#/VB block; evaluated via the opt-in Reporting.Expressions.Roslyn package)


    // Subreport (embeds a child report at the element's bounds)
    /// <summary>Registry id of the child report (<see cref="SubreportElement.ReportId"/>).</summary>
    public string SubreportReportId { get => Src<SubreportElement>()?.ReportId ?? string.Empty; set => Mutate<SubreportElement>(e => e with { ReportId = string.IsNullOrWhiteSpace(value) ? null : value }); }
    /// <summary>Parent-context expression yielding the child's data (<see cref="SubreportElement.DataExpression"/>).</summary>
    public string SubreportDataExpression { get => Src<SubreportElement>()?.DataExpression ?? string.Empty; set => Mutate<SubreportElement>(e => e with { DataExpression = string.IsNullOrWhiteSpace(value) ? null : value }); }
    /// <summary>Parameter bindings edited as one <c>name=expression</c> per line. Maps to
    /// <see cref="SubreportElement.ParameterBindings"/>; expressions are evaluated in the parent context.</summary>
    public string SubreportParametersText
    {
        get
        {
            var src = Src<SubreportElement>();
            return src is null ? string.Empty : string.Join("\n", src.ParameterBindings.Select(kv => $"{kv.Key}={kv.Value}"));
        }
        set => Mutate<SubreportElement>(e => e with { ParameterBindings = ParseBindings(value) });
    }

    private static Reporting.Common.EquatableDictionary<string, string> ParseBindings(string? text)
    {
        var pairs = new List<KeyValuePair<string, string>>();
        foreach (var line in (text ?? string.Empty).Split('\n'))
        {
            var trimmed = line.Trim();
            var eq = trimmed.IndexOf('=');
            if (eq <= 0) continue; // skip blank lines and lines without a key
            var key = trimmed[..eq].Trim();
            if (key.Length == 0) continue;
            pairs.Add(new KeyValuePair<string, string>(key, trimmed[(eq + 1)..].Trim()));
        }
        // Last binding for a repeated key wins — ImmutableDictionary would otherwise throw on dupes.
        return new Reporting.Common.EquatableDictionary<string, string>(
            pairs.GroupBy(p => p.Key).Select(g => g.Last()));
    }

    // Gauge (scalars + coloured ranges)
    public GaugeKind GaugeType { get => Src<GaugeElement>()?.Kind ?? GaugeKind.Radial; set => Mutate<GaugeElement>(e => e with { Kind = value }); }
    public string GaugeValue { get => Src<GaugeElement>()?.ValueExpression ?? "0"; set => Mutate<GaugeElement>(e => e with { ValueExpression = value }); }
    public string GaugeMin { get => Src<GaugeElement>()?.MinimumExpression ?? "0"; set => Mutate<GaugeElement>(e => e with { MinimumExpression = value }); }
    public string GaugeMax { get => Src<GaugeElement>()?.MaximumExpression ?? "100"; set => Mutate<GaugeElement>(e => e with { MaximumExpression = value }); }
    public IReadOnlyList<GaugeRange> GaugeRanges => Src<GaugeElement>()?.Ranges.ToList() ?? [];
    public void AddGaugeRange() => Mutate<GaugeElement>(e => e with { Ranges = Append(e.Ranges, new GaugeRange("0", "50", "#16A34A")) });
    public void RemoveGaugeRange(int index) => Mutate<GaugeElement>(e => e with { Ranges = RemoveAt(e.Ranges, index) });
    public void SetGaugeRange(int index, string? start = null, string? end = null, string? color = null)
        => Mutate<GaugeElement>(e => e with { Ranges = ReplaceAt(e.Ranges, index, r => new GaugeRange(start ?? r.StartExpression, end ?? r.EndExpression, color ?? r.ColorHex)) });

    // Indicator (scalars + KPI states)
    public IndicatorKind IndicatorType { get => Src<IndicatorElement>()?.Kind ?? IndicatorKind.DirectionalArrow; set => Mutate<IndicatorElement>(e => e with { Kind = value }); }
    public string IndicatorValue { get => Src<IndicatorElement>()?.ValueExpression ?? "0"; set => Mutate<IndicatorElement>(e => e with { ValueExpression = value }); }
    public IReadOnlyList<IndicatorState> IndicatorStates => Src<IndicatorElement>()?.States.ToList() ?? [];
    public void AddIndicatorState() => Mutate<IndicatorElement>(e => e with { States = Append(e.States, new IndicatorState("0", "50", "")) });
    public void RemoveIndicatorState(int index) => Mutate<IndicatorElement>(e => e with { States = RemoveAt(e.States, index) });
    public void SetIndicatorState(int index, string? start = null, string? end = null, string? icon = null)
        => Mutate<IndicatorElement>(e => e with { States = ReplaceAt(e.States, index, s => new IndicatorState(start ?? s.StartExpression, end ?? s.EndExpression, icon ?? s.IconName)) });

    // Tablix (columns derived from Cells: row 0 = header label, row 1 = detail expression)
    public string TablixMasterRelation
    {
        get => Src<TablixElement>()?.MasterRelation ?? string.Empty;
        set => Mutate<TablixElement>(e => e with { MasterRelation = string.IsNullOrWhiteSpace(value) ? null : value });
    }

    public string TablixDataSet { get => Src<TablixElement>()?.DataSetName ?? string.Empty; set => Mutate<TablixElement>(e => e with { DataSetName = string.IsNullOrWhiteSpace(value) ? null : value }); }

    // ── Tablix matrix / crosstab ─────────────────────────────────────────────────
    /// <summary>True when the Tablix is a matrix (has both a row group and a column group). The
    /// PropertyGrid swaps the flat-column editor for the matrix fields below.</summary>
    public bool TablixIsMatrix => Src<TablixElement>() is { RowGroups.Count: > 0, ColumnGroups.Count: > 0 };

    /// <summary>Row-group expression (left axis of the matrix). Maps to <c>RowGroups[0]</c>.</summary>
    public string TablixRowGroup
    {
        get { var t = Src<TablixElement>(); return t is { RowGroups.Count: > 0 } ? t.RowGroups[0].GroupExpression ?? string.Empty : string.Empty; }
        set => Mutate<TablixElement>(e => e with { RowGroups = SingleGroup("Rows", value) });
    }

    /// <summary>Column-group expression (top axis of the matrix). Maps to <c>ColumnGroups[0]</c>.</summary>
    public string TablixColumnGroup
    {
        get { var t = Src<TablixElement>(); return t is { ColumnGroups.Count: > 0 } ? t.ColumnGroups[0].GroupExpression ?? string.Empty : string.Empty; }
        set => Mutate<TablixElement>(e => e with { ColumnGroups = SingleGroup("Cols", value) });
    }

    /// <summary>All row-group levels (left axis), one expression per line, outer→inner. One line is a
    /// single-level matrix; add lines to <b>nest</b>. Maps to the whole <c>RowGroups</c> array.</summary>
    public string TablixRowGroupsText
    {
        get { var t = Src<TablixElement>(); return t is null ? string.Empty : string.Join("\n", t.RowGroups.Select(g => g.GroupExpression ?? string.Empty)); }
        set => Mutate<TablixElement>(e => e with { RowGroups = GroupsFromText("Rows", value, e.RowGroups) });
    }

    /// <summary>All column-group levels (top axis), one expression per line, outer→inner. Maps to the
    /// whole <c>ColumnGroups</c> array.</summary>
    public string TablixColumnGroupsText
    {
        get { var t = Src<TablixElement>(); return t is null ? string.Empty : string.Join("\n", t.ColumnGroups.Select(g => g.GroupExpression ?? string.Empty)); }
        set => Mutate<TablixElement>(e => e with { ColumnGroups = GroupsFromText("Cols", value, e.ColumnGroups) });
    }

    /// <summary>SSRS-style group totals: a subtotal row after each outer row-group block plus a grand total
    /// row at the bottom. Maps to <c>TablixElement.RowSubtotals</c>.</summary>
    public bool TablixRowSubtotals
    {
        get => Src<TablixElement>()?.RowSubtotals ?? false;
        set => Mutate<TablixElement>(e => e with { RowSubtotals = value });
    }

    /// <summary>Column-axis group totals: a subtotal column after each outer column-group block plus a grand
    /// total column at the right. Maps to <c>TablixElement.ColumnSubtotals</c>.</summary>
    public bool TablixColumnSubtotals
    {
        get => Src<TablixElement>()?.ColumnSubtotals ?? false;
        set => Mutate<TablixElement>(e => e with { ColumnSubtotals = value });
    }

    /// <summary>Subtotal label template — <c>{0}</c> is the group value (e.g. "Total {0}"). Empty = default.
    /// Maps to <c>TablixElement.SubtotalLabel</c>.</summary>
    public string TablixSubtotalLabel
    {
        get => Src<TablixElement>()?.SubtotalLabel ?? string.Empty;
        set => Mutate<TablixElement>(e => e with { SubtotalLabel = string.IsNullOrWhiteSpace(value) ? null : value });
    }

    /// <summary>Grand-total label. Empty = default ("Total geral"). Maps to
    /// <c>TablixElement.GrandTotalLabel</c>.</summary>
    public string TablixGrandTotalLabel
    {
        get => Src<TablixElement>()?.GrandTotalLabel ?? string.Empty;
        set => Mutate<TablixElement>(e => e with { GrandTotalLabel = string.IsNullOrWhiteSpace(value) ? null : value });
    }

    /// <summary>Message shown (centred) when the bound dataset has no rows — RDL <c>NoRowsMessage</c>. Accepts
    /// a literal or an expression ("=…"). Empty = nothing rendered. Maps to <c>TablixElement.NoRowsMessage</c>.</summary>
    public string TablixNoRowsMessage
    {
        get => Src<TablixElement>()?.NoRowsMessage ?? string.Empty;
        set => Mutate<TablixElement>(e => e with { NoRowsMessage = string.IsNullOrWhiteSpace(value) ? null : value });
    }

    /// <summary>SortExpression of the primary (outermost) row group — orders the group instances down the
    /// left axis. Empty = data order. Maps to <c>RowGroups[0].SortExpression</c>.</summary>
    public string TablixRowGroupSort
    {
        get { var t = Src<TablixElement>(); return t is { RowGroups.Count: > 0 } ? t.RowGroups[0].SortExpression ?? string.Empty : string.Empty; }
        set => Mutate<TablixElement>(e => e with { RowGroups = WithSort(e.RowGroups, 0, value, null) });
    }

    /// <summary>Whether the primary row group sorts descending.</summary>
    public bool TablixRowGroupSortDescending
    {
        get { var t = Src<TablixElement>(); return t is { RowGroups.Count: > 0 } && t.RowGroups[0].SortDescending; }
        set => Mutate<TablixElement>(e => e with { RowGroups = WithSort(e.RowGroups, 0, null, value) });
    }

    /// <summary>SortExpression of the primary (outermost) column group. Maps to <c>ColumnGroups[0].SortExpression</c>.</summary>
    public string TablixColumnGroupSort
    {
        get { var t = Src<TablixElement>(); return t is { ColumnGroups.Count: > 0 } ? t.ColumnGroups[0].SortExpression ?? string.Empty : string.Empty; }
        set => Mutate<TablixElement>(e => e with { ColumnGroups = WithSort(e.ColumnGroups, 0, value, null) });
    }

    /// <summary>Whether the primary column group sorts descending.</summary>
    public bool TablixColumnGroupSortDescending
    {
        get { var t = Src<TablixElement>(); return t is { ColumnGroups.Count: > 0 } && t.ColumnGroups[0].SortDescending; }
        set => Mutate<TablixElement>(e => e with { ColumnGroups = WithSort(e.ColumnGroups, 0, null, value) });
    }

    /// <summary>Top-left corner label of the matrix (cell 0,0).</summary>
    public string TablixCorner
    {
        get => (TablixCellAt(0, 0) as LabelElement)?.Text ?? string.Empty;
        set => Mutate<TablixElement>(e => e with
        {
            Cells = SetTablixCell(e.Cells, 0, 0, current => current is LabelElement label
                ? label with { Text = value }
                : new LabelElement { Text = value, Bounds = Rectangle.Empty }),
        });
    }

    /// <summary>Body value expression — SUMmed per intersection (cell 1,1).</summary>
    public string TablixCellExpr
    {
        get => (TablixCellAt(1, 1) as TextBoxElement)?.Expression ?? string.Empty;
        set => Mutate<TablixElement>(e => e with
        {
            Cells = SetTablixCell(e.Cells, 1, 1, current => current is TextBoxElement textBox
                ? textBox with { Expression = value }
                : new TextBoxElement { Expression = value, Bounds = Rectangle.Empty }),
        });
    }

    /// <summary>Turns matrix mode on/off. Enabling seeds default groups + corner/body cells so the
    /// fields are editable immediately; disabling clears the groups (and falls back to one flat
    /// column so the table still renders something).</summary>
    public void SetTablixMatrix(bool on)
    {
        if (FlatRowTemplate is not null)
        {
            return;
        }
        if (on)
        {
            Mutate<TablixElement>(e => e with
            {
                RowGroups = e.RowGroups.Count > 0 ? e.RowGroups : SingleGroup("Rows", "Fields.Row"),
                ColumnGroups = e.ColumnGroups.Count > 0 ? e.ColumnGroups : SingleGroup("Cols", "Fields.Column"),
                Cells = SeedMatrixCells(e.Cells),
            });
        }
        else
        {
            Mutate<TablixElement>(e => e with
            {
                MasterRelation = null,
                RowGroups = Reporting.Common.EquatableArray<TablixGroup>.Empty,
                ColumnGroups = Reporting.Common.EquatableArray<TablixGroup>.Empty,
            });
            if (TablixColumns.Count == 0)
            {
                AddTablixColumn();
            }
        }
    }

    private static Reporting.Common.EquatableArray<TablixGroup> SingleGroup(string name, string expr)
        => string.IsNullOrWhiteSpace(expr)
            ? Reporting.Common.EquatableArray<TablixGroup>.Empty
            : new Reporting.Common.EquatableArray<TablixGroup>([new TablixGroup(name, expr)]);

    /// <summary>Parses a multi-line group editor (one expression per line, blanks skipped) into an
    /// ordered <c>RowGroups</c>/<c>ColumnGroups</c> array — outer level first. Any SortExpression already
    /// set at a level is preserved <b>by line index</b> (editing the expressions in place keeps the sort;
    /// reordering the lines reassigns the sort to whatever now sits at that position).</summary>
    private static Reporting.Common.EquatableArray<TablixGroup> GroupsFromText(
        string prefix, string? text, Reporting.Common.EquatableArray<TablixGroup> existing)
    {
        var levels = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n')
            .Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        return levels.Length == 0
            ? Reporting.Common.EquatableArray<TablixGroup>.Empty
            : new Reporting.Common.EquatableArray<TablixGroup>(
                levels.Select((e, i) => new TablixGroup($"{prefix}{i}", e,
                    i < existing.Count ? existing[i].SortExpression : null,
                    i < existing.Count && existing[i].SortDescending)).ToArray());
    }

    /// <summary>Returns the groups with the level at <paramref name="index"/> rebuilt to carry a new
    /// SortExpression and/or descending flag (preserving its GroupExpression). No-op if out of range.</summary>
    private static Reporting.Common.EquatableArray<TablixGroup> WithSort(
        Reporting.Common.EquatableArray<TablixGroup> groups, int index, string? sortExpr, bool? descending)
    {
        if (index < 0 || index >= groups.Count)
        {
            return groups;
        }
        var arr = groups.ToArray();
        var g = arr[index];
        arr[index] = g with
        {
            SortExpression = sortExpr is null ? g.SortExpression : (string.IsNullOrWhiteSpace(sortExpr) ? null : sortExpr),
            SortDescending = descending ?? g.SortDescending,
        };
        return new Reporting.Common.EquatableArray<TablixGroup>(arr);
    }

    private ReportElement? TablixCellAt(int row, int col)
        => Src<TablixElement>()?.Cells.FirstOrDefault(c => c.RowIndex == row && c.ColumnIndex == col)?.Content;

    private static Reporting.Common.EquatableArray<TablixCell> SetTablixCell(
        Reporting.Common.EquatableArray<TablixCell> cells, int row, int col, Func<ReportElement?, ReportElement> updateContent)
    {
        var list = cells.ToList();
        int index = list.FindIndex(c => c.RowIndex == row && c.ColumnIndex == col);
        if (index < 0)
        {
            list.Add(new TablixCell(row, col, updateContent(null)));
        }
        else
        {
            var cell = list[index];
            list[index] = cell with { Content = updateContent(cell.Content) };
        }
        return new Reporting.Common.EquatableArray<TablixCell>(list);
    }

    private static Reporting.Common.EquatableArray<TablixCell> SeedMatrixCells(Reporting.Common.EquatableArray<TablixCell> existing)
    {
        var list = existing.ToList();
        if (!list.Any(c => c.RowIndex == 0 && c.ColumnIndex == 0))
        {
            list.Add(new TablixCell(0, 0, new LabelElement { Text = string.Empty, Bounds = Rectangle.Empty }));
        }
        if (!list.Any(c => c.RowIndex == 1 && c.ColumnIndex == 1 && c.Content is TextBoxElement))
        {
            list.Add(new TablixCell(1, 1, new TextBoxElement { Expression = "Fields.Value", Bounds = Rectangle.Empty }));
        }
        return new Reporting.Common.EquatableArray<TablixCell>(list);
    }

    private static EquatableArray<T> Append<T>(EquatableArray<T> arr, T item) where T : IEquatable<T>
    {
        var list = arr.ToList();
        list.Add(item);
        return new EquatableArray<T>(list);
    }

    private static EquatableArray<T> RemoveAt<T>(EquatableArray<T> arr, int index) where T : IEquatable<T>
    {
        var list = arr.ToList();
        if (index >= 0 && index < list.Count)
        {
            list.RemoveAt(index);
        }
        return new EquatableArray<T>(list);
    }

    private static EquatableArray<T> ReplaceAt<T>(EquatableArray<T> arr, int index, Func<T, T> replace) where T : IEquatable<T>
    {
        var list = arr.ToList();
        if (index >= 0 && index < list.Count)
        {
            list[index] = replace(list[index]);
        }
        return new EquatableArray<T>(list);
    }

    /// <summary>Conditional formatting rules. Each rule's condition expression is evaluated
    /// at render time; matching rules layer their style overrides onto the element.</summary>
    public ObservableCollection<ConditionalFormatRule> ConditionalFormats => _appearance.ConditionalFormats;

    /// <summary>Expression bindings keyed by property path.</summary>
    private EquatableDictionary<string, string> _extensions = EquatableDictionary<string, string>.Empty;
    public IReadOnlyDictionary<string, string> PropertyExpressions => Bindings.Values;

    /// <summary>The expression bound to <paramref name="path"/>, or null when the property uses its
    /// static value.</summary>
    public string? GetPropertyExpression(string path) => Bindings.Get(path);

    /// <summary>Binds <paramref name="path"/> to <paramref name="expression"/>, or clears the binding
    /// (reverting to the static value) when the expression is null/blank.</summary>
    public void SetPropertyExpression(string path, string? expression) => Bindings.SetExpression(path, expression);

    /// <summary>Reads a metadata descriptor's current value off the materialized element. The generic
    /// editor uses this so it never needs a hand-written getter per property.</summary>
    public object? GetMetaValue(PropertyGridDescriptor descriptor) => descriptor.Get(ToElement());

    /// <summary>Applies a metadata descriptor's immutable setter and re-hydrates this VM from the
    /// result — so ONE generic editor can drive ANY <c>[PropertyGrid]</c> property (basic or advanced)
    /// without per-property plumbing. The static value lands back in the VM; expression bindings and
    /// every other field are preserved (the change round-trips through <see cref="ToElement"/>).</summary>
    public void ApplyMetaSet(PropertyGridDescriptor descriptor, object? value)
    {
        LoadFrom((ReportElement)descriptor.Set(ToElement(), value));
        RaiseChanged();
    }

    public Rectangle Bounds { get => Common.Bounds; set => Common.Bounds = value; }

    /// <summary>Convert back to the immutable <see cref="ReportElement"/> for serialization
    /// and rendering.</summary>
    public ReportElement ToElement()
    {
        var style = _appearance.ToStyle();

        // Each element family builds itself — see ElementFacet. Advanced elements without a dedicated editor
        // have no facet: they re-emit the original domain element (preserving all its config) with the
        // designer's current bounds.
        ReportElement element =
            ElementFacetRegistry.ForKind(Kind) is { } facet ? facet.Build(this)
            : IsOpaqueAdvanced(Kind) ? (_sourceElement ?? CreateDefaultAdvanced(Kind)) with { Bounds = Bounds }
            : throw new InvalidOperationException($"Unknown kind: {Kind}");

        // Opaque-advanced elements have NO appearance editor, so the flat Style fields are just defaults
        // (Arial/10/Black). Keep the source element's real Style — which may carry null = inherit — instead
        // of materialising it and corrupting the inherited appearance on every metadata edit.
        var effectiveStyle = IsOpaqueAdvanced(Kind) ? element.Style : style;

        return element with
        {
            Id = Id,
            Name = Name,
            Style = effectiveStyle,
            Visible = IsVisible,
            ConditionalFormats = _appearance.BuildFormats(),
            Extensions = _extensions,
            PropertyExpressions = Bindings.Snapshot(),
            Bookmark = string.IsNullOrWhiteSpace(Bookmark) ? null : Bookmark,
            DocumentMapLabel = string.IsNullOrWhiteSpace(DocumentMapLabel) ? null : DocumentMapLabel,
            ToggleItemId = string.IsNullOrWhiteSpace(ToggleItemId) ? null : ToggleItemId,
            InitiallyHidden = InitiallyHidden,
            Action = _navigation.ToAction(),
        };
    }

    private static ReportElement CreateDefaultAdvanced(DesignerElementKind kind) => kind switch
    {
        DesignerElementKind.Tablix => new TablixElement(),
        DesignerElementKind.Gauge => new GaugeElement(),
        DesignerElementKind.DataBar => new DataBarElement(),
        DesignerElementKind.Sparkline => new SparklineElement(),
        DesignerElementKind.Indicator => new IndicatorElement(),
        DesignerElementKind.Map => new MapElement(),
        DesignerElementKind.Subreport => new SubreportElement(),
        _ => new TextBoxElement { Expression = string.Empty },
    };

    /// <summary>Creates a deep copy of this element with a fresh <see cref="Id"/>. Used by the
    /// designer clipboard for copy/paste.</summary>
    public ElementViewModel Clone()
    {
        var c = new ElementViewModel(Kind, Guid.NewGuid().ToString("n"))
        {
            FillColor = FillColor,
            KeepTogether = KeepTogether,
            CornerRadiusMm = CornerRadiusMm,
            InlineImageData = InlineImageData is null ? null : (byte[])InlineImageData.Clone(),
            Symbology = Symbology,
            Gs1 = Gs1,
            QrEcc = QrEcc,
            MatrixShape = MatrixShape,
            MatrixColumns = MatrixColumns,
            MatrixRows = MatrixRows,
            Pdf417Rows = Pdf417Rows,
            Pdf417Columns = Pdf417Columns,
            Pdf417RowHeight = Pdf417RowHeight,
            Pdf417ErrorCorrection = Pdf417ErrorCorrection,
            Pdf417Compaction = Pdf417Compaction,
            InputMode = InputMode,
            QuietZoneModules = QuietZoneModules,
            TextEncoding = TextEncoding,
            BarcodeShowText = BarcodeShowText,
            ImageSizing = ImageSizing,
            ImagePath = ImagePath,
            ImageExpression = ImageExpression,
        };
        Common.CopyTo(c.Common);
        _appearance.CopyTo(c._appearance);
        Content.CopyTo(c.Content);
        if (_line is not null) _line.CopyTo(c.Line);
        foreach (var child in Children) // deep-clone container children (fresh ids) so paste duplicates the whole subtree
        {
            c.AttachChild(child.Clone());
        }
        c.ChartKind = ChartKind;
        c.ChartTitle = ChartTitle;
        c.CategoryAxisTitle = CategoryAxisTitle;
        c.ValueAxisTitle = ValueAxisTitle;
        c.ShowLegend = ShowLegend;
        foreach (var s in ChartSeries)
        {
            c.ChartSeries.Add(new ChartSeriesRule
            {
                Name = s.Name,
                CategoryExpression = s.CategoryExpression,
                ValueExpression = s.ValueExpression,
                Color = s.Color,
                SizeExpression = s.SizeExpression,
                HighExpression = s.HighExpression,
                LowExpression = s.LowExpression,
            });
        }

        _navigation.CopyTo(c._navigation);
        // Carry the preserved domain element for opaque-advanced kinds (Tablix/Gauge/.../Subreport/
        // Code). It's an immutable record and Mutate<T> replaces the reference rather than editing
        // in place, so sharing it between the original and the clone is safe — and without this a
        // copy/paste would reset the pasted element to its empty default.
        c._sourceElement = _sourceElement;
        c._extensions = _extensions;
        c.Bindings.Restore(PropertyExpressions);
        return c;
    }

    /// <summary>Inverse of <see cref="ToElement"/> — used when loading a definition.</summary>
    public static ElementViewModel FromElement(ReportElement element)
    {
        var kind = element switch
        {
            LabelElement => DesignerElementKind.Label,
            TextBoxElement => DesignerElementKind.TextBox,
            LineElement => DesignerElementKind.Line,
            RectangleElement => DesignerElementKind.Rectangle,
            EllipseElement => DesignerElementKind.Ellipse,
            ImageElement => DesignerElementKind.Image,
            ChartElement => DesignerElementKind.Chart,
            TablixElement => DesignerElementKind.Tablix,
            GaugeElement => DesignerElementKind.Gauge,
            DataBarElement => DesignerElementKind.DataBar,
            SparklineElement => DesignerElementKind.Sparkline,
            IndicatorElement => DesignerElementKind.Indicator,
            MapElement => DesignerElementKind.Map,
            // Subreport / Code have no editor yet but MUST be preserved: mapping them to their
            // own kinds (vs. the TextBox catch-all) routes them through the opaque _sourceElement
            // path so a load → edit → save cycle keeps their config intact.
            SubreportElement => DesignerElementKind.Subreport,
            // QR is a separate designer kind so the toolbox / outline / property grid can
            // give it dedicated affordances (ECC picker, square sizing default, no text strip).
            BarcodeElement { Symbology: BarcodeSymbology.QrCode } => DesignerElementKind.QrCode,
            BarcodeElement => DesignerElementKind.Barcode,
            _ => DesignerElementKind.External,
        };
        var vm = new ElementViewModel(kind, element.Id);
        vm.LoadFrom(element);
        return vm;
    }

    /// <summary>Re-hydrates this view model from an immutable <paramref name="element"/> — the inverse of
    /// <see cref="ToElement"/>. Used by <see cref="FromElement"/> on load and by
    /// <see cref="ApplyMetaSet"/> to push a metadata-driven change back in place. Mutable collections are
    /// cleared first so re-loading stays idempotent (no duplicated rows).</summary>
    internal void LoadFrom(ReportElement element)
    {
        ConditionalFormats.Clear();
        ChartSeries.Clear();
        DrillthroughParameters.Clear();
        // Preserve child identity across parent snapshots so earlier child commands still target live nodes.
        if (element is not RectangleElement container || !Children.Select(c => c.Id).SequenceEqual(container.Children.Select(c => c.Id)))
            DetachAllChildren();
        Bindings.Clear();

        Name = element.Name;
        Bounds = element.Bounds;
        _appearance.LoadFrom(element.Style);
        IsVisible = element.Visible;
        // The facet that owns this element's TYPE pulls its own fields in. No facet (an opaque/advanced
        // element, or one whose kind fell through to the TextBox catch-all) means only the shared fields
        // below are read — exactly what the previous per-type switch did when no case matched.
        ElementFacetRegistry.ForElement(element)?.Read(this, element);
        _appearance.LoadFormats(element.ConditionalFormats);
        _extensions = element.Extensions;
        Bindings.Restore(element.PropertyExpressions);

        _navigation.LoadFrom(element);
        // Preserve the full domain element for advanced kinds without a dedicated editor, so
        // re-saving doesn't degrade them (they'd otherwise fall back to a TextBox).
        _sourceElement = IsOpaqueAdvanced(Kind) ? element : null;
    }
}
