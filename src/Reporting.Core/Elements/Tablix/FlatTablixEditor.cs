using Reporting.Common;

namespace Reporting.Elements;

/// <summary>Immutable structural edits on physical columns and template rows of flat tables.</summary>
public sealed class FlatTablixEditor
{
    /// <summary>Maximum editable number of rows or columns.</summary>
    public const int MaximumAxisLength = 16384;
    private readonly TablixElement _table;
    private readonly FlatTablixTemplate _grid;

    /// <summary>Checks the source template before editing.</summary>
    public FlatTablixEditor(TablixElement table)
    {
        _table = table;
        _grid = new(table);
        if (table.RowGroups.Count > 0 && table.ColumnGroups.Count > 0 ||
            _grid.Columns > MaximumAxisLength || (long)_grid.HeaderRows + _grid.DetailRows > MaximumAxisLength ||
            _grid.HasInvalidRows || _grid.HasInvalidSpans)
        {
            throw new ArgumentException("A valid flat table is required.", nameof(table));
        }
    }

    /// <summary>Check a rectangular selection of anchors from the current definition.</summary>
    public FlatTablixMerge PlanMerge(IEnumerable<TablixCell> selection) => new(_table, selection);

    /// <summary>Insert at a zero-based boundary in the specified block.</summary>
    public TablixElement InsertRow(int index, bool header)
    {
        int count = header ? _grid.HeaderRows : _grid.DetailRows;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, count);
        return Edit(true, header ? index : checked(index + _grid.HeaderRows), true, header);
    }

    /// <summary>Remove a physical template row, retaining at least one detail row.</summary>
    public TablixElement RemoveRow(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, checked(_grid.HeaderRows + _grid.DetailRows));
        if (index >= _grid.HeaderRows && _grid.DetailRows == 1)
        {
            throw new InvalidOperationException("The table requires a detail row.");
        }
        return Edit(true, index, false, index < _grid.HeaderRows);
    }

    /// <summary>Insert before the specified zero-based column, or append at the end.</summary>
    public TablixElement InsertColumn(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _grid.Columns);
        return Edit(false, index, true, false);
    }

    /// <summary>Remove a physical column and shrink affected spans.</summary>
    public TablixElement RemoveColumn(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _grid.Columns);
        if (_grid.Columns == 1) throw new InvalidOperationException("The table requires a column.");
        return Edit(false, index, false, false);
    }

    private TablixElement Edit(bool row, int index, bool insert, bool header)
    {
        if (insert && (row ? _grid.HeaderRows + _grid.DetailRows : _grid.Columns) >= MaximumAxisLength)
        {
            throw new InvalidOperationException("The table has reached the editing limit.");
        }
        int delta = insert ? 1 : -1;
        int length = row ? _grid.Columns : checked(_grid.HeaderRows + _grid.DetailRows);
        var cells = new List<TablixCell>();
        var covered = new List<(int Start, int End)>();
        foreach (var cell in _table.Cells)
        {
            int start = row ? cell.RowIndex : cell.ColumnIndex;
            int span = row ? cell.RowSpan : cell.ColumnSpan;
            if (start > index || insert && start == index)
            {
                cells.Add(row ? cell with { RowIndex = start + delta } : cell with { ColumnIndex = start + delta });
            }
            else if (start + span <= index)
            {
                cells.Add(cell);
            }
            else if (insert || span > 1)
            {
                cells.Add(row ? cell with { RowSpan = span + delta } : cell with { ColumnSpan = span + delta });
                if (insert)
                {
                    int offset = row ? cell.ColumnIndex : cell.RowIndex;
                    covered.Add((offset, offset + (row ? cell.ColumnSpan : cell.RowSpan)));
                }
            }
        }

        if (insert)
        {
            int cursor = 0;
            foreach (var interval in covered.OrderBy(i => i.Start).Append((Start: length, End: length)))
            {
                while (cursor < interval.Start)
                {
                    int r = row ? index : cursor;
                    int c = row ? cursor : index;
                    ReportElement content = (row ? header : r < _grid.HeaderRows)
                        ? new LabelElement { Text = "Column" }
                        : new TextBoxElement { Expression = "" };
                    cells.Add(new TablixCell(r, c, content));
                    cursor++;
                }
                cursor = interval.End;
            }
        }

        var result = _table with
        {
            HeaderRowCount = checked(_grid.HeaderRows + (row && header ? delta : 0)),
            DetailRowCount = checked(_grid.DetailRows + (row && !header ? delta : 0)),
            Cells = new(cells),
            RowHeights = row ? ShiftHeights(index, insert) : _table.RowHeights,
            ColumnWidths = row ? _table.ColumnWidths : ShiftWidths(index, insert),
        };
        var layout = new FlatTablixTemplate(result);
        if (layout.HasInvalidRows || layout.HasInvalidSpans)
        {
            throw new InvalidOperationException("The edit would create invalid table cells.");
        }
        int expected = _grid.Columns + (row ? 0 : delta);
        return layout.Columns >= expected ? result : result with
        {
            ColumnWidths = new(FlatTablixTemplate.ResolveWeights(result.ColumnWidths, expected))
        };
    }

    private EquatableArray<double> ShiftHeights(int index, bool insert)
    {
        if (_table.RowHeights.Count == 0) return default;
        var values = Enumerable.Range(0, _grid.HeaderRows + _grid.DetailRows)
            .Select(i => FlatTablixTemplate.HeightMm(_table, i)).ToList();
        if (insert) values.Insert(index, FlatTablixTemplate.DefaultHeightMm);
        else values.RemoveAt(index);
        return new(values);
    }

    /// <summary>Set one minimum height in millimeters for each header and detail row.</summary>
    public TablixElement WithRowHeights(params double[] heights)
    {
        ArgumentNullException.ThrowIfNull(heights);
        if (heights.Length != _grid.HeaderRows + _grid.DetailRows || !heights.All(FlatTablixTemplate.IsHeight))
        {
            throw new ArgumentException("Provide one height between 0.1 and 10000 mm per template row.", nameof(heights));
        }
        return _table with { RowHeights = new(heights.ToArray()) };
    }

    /// <summary>Resize one row without changing the neighboring rows.</summary>
    public TablixElement ResizeRow(int index, double heightMm)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _grid.HeaderRows + _grid.DetailRows);
        var heights = Enumerable.Range(0, _grid.HeaderRows + _grid.DetailRows)
            .Select(i => i == index ? heightMm : FlatTablixTemplate.HeightMm(_table, i)).ToArray();
        return WithRowHeights(heights);
    }

    private EquatableArray<double> ShiftWidths(int index, bool insert)
    {
        if (_table.ColumnWidths.Count == 0) return default;
        var weights = FlatTablixTemplate.ResolveWeights(_table.ColumnWidths, _grid.Columns).ToList();
        if (insert) weights.Insert(index, weights.Average());
        else weights.RemoveAt(index);
        return new(weights);
    }

    /// <summary>Change the split between two neighbors without moving other boundaries.</summary>
    public TablixElement ResizeColumn(int left, double fraction, double minimumFraction)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(left);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(left, _grid.Columns - 1);
        if (!double.IsFinite(fraction) || !double.IsFinite(minimumFraction) || minimumFraction <= 0 || minimumFraction > 0.5)
        {
            throw new ArgumentOutOfRangeException(nameof(fraction));
        }
        var weights = FlatTablixTemplate.ResolveWeights(_table.ColumnWidths, _grid.Columns);
        double pair = weights[left] + weights[left + 1];
        fraction = Math.Clamp(fraction, minimumFraction, 1 - minimumFraction);
        weights[left] = pair * fraction;
        weights[left + 1] = pair - weights[left];
        return WithWidths(weights);
    }

    /// <summary>Equalize an inclusive column range without changing its total weight.</summary>
    public TablixElement DistributeColumns(int first, int last)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(first);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(last, first);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(last, _grid.Columns);
        var weights = FlatTablixTemplate.ResolveWeights(_table.ColumnWidths, _grid.Columns);
        double average = weights[first..(last + 1)].Average();
        Array.Fill(weights, average, first, last - first + 1);
        return WithWidths(weights);
    }

    /// <summary>Replace the relative weights of all physical columns.</summary>
    public TablixElement WithWidths(params double[] weights)
    {
        if (weights.Length != _grid.Columns || weights.Any(w => !double.IsFinite(w) || w <= 0) ||
            !double.IsFinite(weights.Sum()))
        {
            throw new ArgumentException("Supply one positive finite weight per column.", nameof(weights));
        }
        return _table with { ColumnWidths = new(weights.ToArray()) };
    }
}
