using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.CodeFirst;

/// <summary>
/// Fluent builder for a banded <see cref="TablixElement"/> table. Each <see cref="Column(string, string, double)"/>
/// adds a header label (cell row 0) and a per-row detail cell (cell row 1); the renderer draws
/// the header once and repeats the detail row for every record of the bound data source.
/// </summary>
public sealed partial class TablixBuilder
{
    private readonly List<(string Header, string Expression, double Width, string? HeaderId)> _columns = [];
    private string? _dataSet;
    private string? _masterRelation;
    private TablixElement? _flatTemplate;
    private double[]? _weights;
    private double[]? _heights;

    /// <summary>Set minimum row heights in millimeters, header rows first and then repeating detail rows.</summary>
    public TablixBuilder RowHeights(params double[] heights)
    {
        ArgumentNullException.ThrowIfNull(heights);
        _heights = heights.ToArray();
        return this;
    }

    /// <summary>Sets one positive relative width per column of a flat table, including multi-row templates.</summary>
    public TablixBuilder ColumnWidths(params double[] weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        _weights = weights.ToArray();
        return this;
    }

    /// <summary>Defines the static header and repeating detail rows. Cell coordinates are zero-based
    /// across both blocks. Each span must fit entirely inside one block.</summary>
    public TablixBuilder TemplateRows(int headerRows, int detailRows, params TablixCell[] cells)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(headerRows);
        ArgumentOutOfRangeException.ThrowIfLessThan(detailRows, 1);
        ArgumentNullException.ThrowIfNull(cells);
        var table = new TablixElement
        {
            Bounds = Rectangle.Empty,
            HeaderRowCount = headerRows,
            DetailRowCount = detailRows,
            Cells = new EquatableArray<TablixCell>(cells.ToArray()),
        };
        var template = new FlatTablixTemplate(table);
        if (template.HasInvalidRows || template.HasInvalidSpans)
        {
            throw new ArgumentException("Cells must occupy non-overlapping rectangles within their template block.", nameof(cells));
        }
        _flatTemplate = table;
        return this;
    }

    /// <summary>Binds the table to a named data source. Defaults to the report's primary source.</summary>
    public TablixBuilder DataSet(string name)
    {
        _dataSet = name;
        return this;
    }

    /// <summary>Restricts the matrix to child rows of the current detail record using a named report relation.</summary>
    public TablixBuilder MasterRelation(string? name)
    {
        _masterRelation = string.IsNullOrWhiteSpace(name) ? null : name;
        return this;
    }

    /// <summary>Adds a column with a header label and a per-row detail expression
    /// (raw like <c>"Fields.produto"</c> or a template like <c>"{Fields.total:C}"</c>).
    /// <paramref name="width"/> is an optional relative weight: leave it <c>0</c> for an equal
    /// share, or pass e.g. <c>2</c> to make this column twice as wide as a <c>1</c>-weight column.
    /// Weights only take effect when at least one column sets one.</summary>
    public TablixBuilder Column(string header, string expression, double width = 0, string? headerId = null)
    {
        _columns.Add((header, expression, width, headerId));
        return this;
    }

    /// <summary>Adds a weighted column without an explicit header ID.</summary>
    public TablixBuilder Column(string header, string expression, double width)
        => Column(header, expression, width, null);

    private readonly List<(string Expr, string? Sort, bool Desc)> _rowGroups = [];
    private readonly List<(string Expr, string? Sort, bool Desc)> _columnGroups = [];
    private string? _corner;
    private string? _cornerId;
    private string? _cellExpression;
    private Func<Style, Style>? _cellStyle;
    private readonly List<ConditionalFormat> _cellConditionalFormats = [];
    private readonly List<TablixCell> _measures = [];
    private bool _rowSubtotals;
    private bool _columnSubtotals;
    private string? _subtotalLabel;
    private string? _grandTotalLabel;
    private string? _noRowsMessage;
    private bool _repeatColumnHeaders = true;
    private bool _keepTogether;
    private Unit _minColumnWidth = Unit.Zero;

    /// <summary>Turns the Tablix into a matrix/crosstab: groups data rows by this expression down
    /// the left axis. Call more than once to <b>nest</b> row groups (outer→inner). Pair with
    /// <see cref="ColumnGroup"/> and <see cref="Cell"/>. Pass <paramref name="sortExpression"/> to order
    /// the group instances (e.g. <c>"Fields.total"</c>) ascending, or set <paramref name="descending"/>.</summary>
    public TablixBuilder RowGroup(string expression, string? sortExpression = null, bool descending = false)
    {
        _rowGroups.Add((expression, sortExpression, descending));
        return this;
    }

    /// <summary>Groups data rows by this expression across the top axis of a matrix. Call more than
    /// once to <b>nest</b> column groups (outer→inner). Optionally order the group instances by
    /// <paramref name="sortExpression"/> (<paramref name="descending"/> to reverse).</summary>
    public TablixBuilder ColumnGroup(string expression, string? sortExpression = null, bool descending = false)
    {
        _columnGroups.Add((expression, sortExpression, descending));
        return this;
    }

    /// <summary>Top-left corner label of a matrix (optional).</summary>
    public TablixBuilder Corner(string label, string? id = null)
    {
        _corner = label;
        _cornerId = id;
        return this;
    }

    /// <summary>The matrix body cell's value expression, optionally styled (ForeColor/Font/alignment honoured by the
    /// matrix renderer; e.g. <c>.Cell("Fields.Total", s =&gt; s with { HorizontalAlignment = HorizontalAlignment.Right })</c>).</summary>
    public TablixBuilder Cell(string valueExpression, Func<Style, Style>? style = null)
    {
        _cellExpression = valueExpression;
        _cellStyle = style;
        return this;
    }

    /// <summary>Appends a measure to the matrix and evaluates its expression for each record.
    /// A value declared with <see cref="Cell"/> occupies the first measure column.</summary>
    public TablixBuilder Measure(string title, string expression, TablixAggregation aggregation = TablixAggregation.Sum,
        Func<Style, Style>? style = null, IEnumerable<ConditionalFormat>? conditionalFormats = null,
        string? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        string functionName = aggregation switch
        {
            TablixAggregation.Sum => "Sum",
            TablixAggregation.Count => "Count",
            _ => throw new ArgumentOutOfRangeException(nameof(aggregation)),
        };
        var content = new TextBoxElement
        {
            Id = id ?? Guid.NewGuid().ToString("n"),
            Expression = $"{functionName}({expression})",
            Bounds = Rectangle.Empty,
            Style = style?.Invoke(Style.Default) ?? Style.Default,
            ConditionalFormats = conditionalFormats is null ? EquatableArray<ConditionalFormat>.Empty : new(conditionalFormats),
        };
        _measures.Add(new TablixCell(1, _measures.Count + 1, content) { MeasureTitle = title });
        return this;
    }

    /// <summary>Adds a CONDITIONAL FORMAT to the matrix body cell: when <paramref name="condition"/> holds for a
    /// given intersection, <paramref name="style"/> overlays the base cell style. The condition sees that cell's
    /// aggregate as <c>Value</c> (or <c>Fields.Value</c>) — e.g.
    /// <c>.CellConditionalFormat("Value &lt; 0", Style.Default with { ForeColor = Color.Red })</c> paints the
    /// negative cells red, or a <c>BackgroundColor</c> overlay makes a heat-map. Call more than once; formats apply in
    /// declaration order. Matrix mode only.</summary>
    public TablixBuilder CellConditionalFormat(string condition, Style style, bool enabled = true, bool stopIfTrue = false)
    {
        _cellConditionalFormats.Add(new ConditionalFormat(condition, style, enabled, stopIfTrue));
        return this;
    }

    /// <summary>Enables SSRS-style group totals: a subtotal row after each outer row-group block plus a
    /// grand total row at the bottom (each summing the body per column). Matrix mode only.</summary>
    public TablixBuilder RowSubtotals(bool enabled = true) { _rowSubtotals = enabled; return this; }

    /// <summary>Enables column-axis group totals: a subtotal column after each outer column-group block plus
    /// a grand total column at the right (each summing the body per row) — the mirror of
    /// <see cref="RowSubtotals"/>. Matrix mode only.</summary>
    public TablixBuilder ColumnSubtotals(bool enabled = true) { _columnSubtotals = enabled; return this; }

    /// <summary>Overrides the total labels. <paramref name="subtotal"/> uses <c>{0}</c> for the group value
    /// (default <c>"Total {0}"</c>); <paramref name="grandTotal"/> is the overall total (default
    /// <c>"Total geral"</c>). Pass null to keep a default. Applies to both row and column totals.</summary>
    public TablixBuilder TotalLabels(string? subtotal = null, string? grandTotal = null)
    {
        _subtotalLabel = subtotal;
        _grandTotalLabel = grandTotal;
        return this;
    }

    /// <summary>Message shown (centred, in place of the grid) when the bound dataset yields no rows — the
    /// RDL <c>NoRowsMessage</c>. Accepts a literal or an expression (<c>"=…"</c>). Applies to both modes.</summary>
    public TablixBuilder NoRowsMessage(string message)
    {
        _noRowsMessage = message;
        return this;
    }

    /// <summary>When the matrix is taller than the page it splits across pages by row; this controls whether the
    /// column header is reprinted at the top of each continuation page (default <c>true</c>, SSRS-style). Matrix mode.</summary>
    public TablixBuilder RepeatColumnHeaders(bool enabled = true) { _repeatColumnHeaders = enabled; return this; }

    /// <summary>Keeps the whole matrix together on one page instead of paginating it by row (it overflows if it
    /// doesn't fit). The opt-out of row-level pagination — default is to paginate. Matrix mode.</summary>
    public TablixBuilder KeepTogether(bool enabled = true) { _keepTogether = enabled; return this; }

    /// <summary>Sets a minimum width per column (in millimetres). A matrix whose columns no longer fit its declared
    /// width then paginates HORIZONTALLY — splitting the columns across page tiles (SSRS "Across then Down"), with
    /// the row headers repeated on each tile — instead of squeezing every column thinner. Default 0 keeps the
    /// classic squeeze-to-fit. Matrix mode.</summary>
    public TablixBuilder MinColumnWidth(double millimetres) { _minColumnWidth = Unit.FromMm(millimetres); return this; }

    /// <summary>Sets a minimum width per column as a <see cref="Unit"/>; see <see cref="MinColumnWidth(double)"/>.</summary>
    public TablixBuilder MinColumnWidth(Unit width) { _minColumnWidth = width; return this; }

    private readonly List<Func<TablixElement, TablixElement>> _copies = [];

    /// <summary>Copy a rectangle after styling, in call order. All coordinates are zero-based.</summary>
    public TablixBuilder CopyRange(int row, int column, int rows, int columns, int targetRow, int targetColumn)
    {
        _copies.Add(table => FlatTablixRange.Copy(table, row, column, rows, columns)
            .Paste(table, targetRow, targetColumn));
        return this;
    }

    internal TablixElement Build()
    {
        var table = ApplyCellChanges(BuildTable());
        foreach (var copy in _copies) table = copy(table);
        if (_heights is not null) table = new FlatTablixEditor(table).WithRowHeights(_heights);
        return _weights is null ? table : new FlatTablixEditor(table).WithWidths(_weights);
    }

    private TablixElement BuildTable()
    {
        if (_masterRelation is not null && (_rowGroups.Count == 0 || _columnGroups.Count == 0))
        {
            throw new InvalidOperationException("A master relation requires a matrix with row and column groups.");
        }
        if (_flatTemplate is not null)
        {
            if (_columns.Count != 0 || _rowGroups.Count != 0 || _columnGroups.Count != 0 || _measures.Count != 0 ||
                _cellExpression is not null)
            {
                throw new InvalidOperationException("TemplateRows defines a flat table and cannot be combined with columns or matrix cells.");
            }
            return _flatTemplate with
            {
                DataSetName = _dataSet,
                NoRowsMessage = _noRowsMessage,
                RepeatColumnHeaders = _repeatColumnHeaders,
                KeepTogether = _keepTogether,
            };
        }
        // Matrix mode: one or more row groups + column groups (nested outer→inner) + a body value
        // form a crosstab. Horizontal body cells share the same row and column group axes.
        if (_rowGroups.Count > 0 && _columnGroups.Count > 0)
        {
            return new TablixElement
            {
                Bounds = Rectangle.Empty,
                DataSetName = _dataSet,
                MasterRelation = _masterRelation,
                RowGroups = new EquatableArray<TablixGroup>(
                    _rowGroups.Select((g, i) => new TablixGroup($"Rows{i}", g.Expr, g.Sort, g.Desc)).ToArray()),
                ColumnGroups = new EquatableArray<TablixGroup>(
                    _columnGroups.Select((g, i) => new TablixGroup($"Cols{i}", g.Expr, g.Sort, g.Desc)).ToArray()),
                RowSubtotals = _rowSubtotals,
                ColumnSubtotals = _columnSubtotals,
                SubtotalLabel = _subtotalLabel,
                GrandTotalLabel = _grandTotalLabel,
                NoRowsMessage = _noRowsMessage,
                RepeatColumnHeaders = _repeatColumnHeaders,
                KeepTogether = _keepTogether,
                MinColumnWidth = _minColumnWidth,
                Cells = new EquatableArray<TablixCell>(BuildMatrixCells()),
            };
        }

        if (_measures.Count > 0)
        {
            throw new InvalidOperationException("A matrix measure requires both a row group and a column group.");
        }
        var cells = new List<TablixCell>(_columns.Count * 2);
        for (int c = 0; c < _columns.Count; c++)
        {
            cells.Add(new TablixCell(0, c, new LabelElement
            {
                Id = _columns[c].HeaderId ?? Guid.NewGuid().ToString("n"),
                Text = _columns[c].Header,
                Bounds = Rectangle.Empty,
            }));
            cells.Add(new TablixCell(1, c, new TextBoxElement
            {
                Expression = _columns[c].Expression,
                Bounds = Rectangle.Empty,
            }));
        }
        // Only emit ColumnWidths when at least one column carries an explicit weight — keeps the
        // common equal-width table free of redundant metadata.
        var widths = _columns.Any(col => col.Width > 0)
            ? new EquatableArray<double>(_columns.Select(col => col.Width).ToArray())
            : EquatableArray<double>.Empty;
        return new TablixElement
        {
            Bounds = Rectangle.Empty,
            DataSetName = _dataSet,
            Cells = new EquatableArray<TablixCell>(cells),
            ColumnWidths = widths,
            NoRowsMessage = _noRowsMessage,
            RepeatColumnHeaders = _repeatColumnHeaders,
            KeepTogether = _keepTogether,
            MinColumnWidth = _minColumnWidth,
        };
    }

    private IEnumerable<TablixCell> BuildMatrixCells()
    {
        yield return new TablixCell(0, 0, new LabelElement
        {
            Id = _cornerId ?? Guid.NewGuid().ToString("n"),
            Text = _corner ?? string.Empty,
            Bounds = Rectangle.Empty
        });
        bool hasValueCell = _cellExpression is not null || _measures.Count == 0;
        if (hasValueCell)
        {
            yield return new TablixCell(1, 1, new TextBoxElement
            {
                Expression = _cellExpression ?? "0",
                Bounds = Rectangle.Empty,
                Style = _cellStyle?.Invoke(Style.Default) ?? Style.Default,
                ConditionalFormats = new EquatableArray<ConditionalFormat>(_cellConditionalFormats),
            });
        }
        foreach (var measure in _measures)
        {
            yield return hasValueCell ? measure with { ColumnIndex = measure.ColumnIndex + 1 } : measure;
        }
    }
}
