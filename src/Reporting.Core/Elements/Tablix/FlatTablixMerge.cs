namespace Reporting.Elements;

/// <summary>Validates a selection against one immutable template before changing any cell.</summary>
public sealed class FlatTablixMerge
{
    private readonly TablixElement _table;
    private readonly TablixCell[] _cells;
    private readonly int _rows;
    private readonly int _columns;

    /// <summary>Limit the number of new anchors materialized by one split.</summary>
    public const int MaximumArea = 16384;

    /// <summary>Non-empty anchors, including otherwise blank cells with bindings or custom styles.</summary>
    public IReadOnlyList<TablixCell> Candidates { get; } = [];

    /// <summary>Reason the current selection cannot be merged or split.</summary>
    public string? Problem { get; }

    /// <summary>Whether this operation splits one existing merged cell.</summary>
    public bool IsSplit => _cells.Length == 1 && (_rows > 1 || _columns > 1);

    internal FlatTablixMerge(TablixElement table, IEnumerable<TablixCell> selection)
    {
        _table = table;
        var selected = new HashSet<TablixCell>(selection, ReferenceEqualityComparer.Instance);
        _cells = table.Cells.Where(selected.Contains).OrderBy(c => c.RowIndex).ThenBy(c => c.ColumnIndex).ToArray();
        if (_cells.Length != selected.Count || _cells.Length == 0)
        {
            Problem = "Select cells from the current table.";
            return;
        }
        int top = _cells[0].RowIndex;
        int left = _cells.Min(c => c.ColumnIndex);
        int bottom = _cells.Max(c => c.RowIndex + c.RowSpan);
        _rows = bottom - top;
        _columns = _cells.Max(c => c.ColumnIndex + c.ColumnSpan) - left;
        long area = (long)_rows * _columns;
        if (top < table.HeaderRowCount && bottom > table.HeaderRowCount)
        {
            Problem = "Header and detail cells cannot be merged together.";
        }
        else if (area < 2 || area != _cells.Sum(c => (long)c.RowSpan * c.ColumnSpan))
        {
            Problem = "Select a complete rectangle of adjacent cells.";
        }
        else if (area > MaximumArea)
        {
            Problem = "This selection exceeds the merge size limit.";
        }
        else
        {
            Candidates = Array.AsReadOnly(_cells.Where(HasContent).ToArray());
        }
    }

    private static bool HasContent(TablixCell cell) => cell.MeasureTitle is not null || cell.Content switch
    {
        null => false,
        LabelElement label => label != new LabelElement { Id = label.Id, Text = "" },
        TextBoxElement text => text != new TextBoxElement { Id = text.Id, Expression = "" },
        _ => true,
    };

    /// <summary>Merge a rectangle. Explicitly choose the surviving anchor when several cells have content.</summary>
    public TablixElement Merge(TablixCell? keep = null)
    {
        if (Problem is not null) throw new InvalidOperationException(Problem);
        if (IsSplit) throw new InvalidOperationException("Select more than one cell to merge.");
        if (keep is null && Candidates.Count > 1)
        {
            throw new InvalidOperationException("Choose which cell to keep before merging.");
        }
        var source = keep ?? Candidates.FirstOrDefault() ?? _cells[0];
        var choices = Candidates.Count > 0 ? Candidates : _cells;
        if (!choices.Any(c => ReferenceEquals(c, source)))
        {
            throw new ArgumentException("Choose a retained cell from the available candidates.", nameof(keep));
        }
        var merged = source with
        {
            RowIndex = _cells[0].RowIndex,
            ColumnIndex = _cells[0].ColumnIndex,
            RowSpan = _rows,
            ColumnSpan = _columns,
        };
        var selected = new HashSet<TablixCell>(_cells, ReferenceEqualityComparer.Instance);
        return _table with { Cells = new(_table.Cells.Where(c => !selected.Contains(c)).Append(merged)) };
    }

    /// <summary>Retain the original content at the top left and create independent empty neighbors.</summary>
    public TablixElement Split()
    {
        if (Problem is not null) throw new InvalidOperationException(Problem);
        if (!IsSplit) throw new InvalidOperationException("Select one merged cell.");
        var anchor = _cells[0];
        var cells = _table.Cells.Where(c => !ReferenceEquals(c, anchor)).ToList();
        cells.Add(anchor with { RowSpan = 1, ColumnSpan = 1 });
        for (int r = 0; r < _rows; r++)
        {
            for (int c = 0; c < _columns; c++)
            {
                if (r == 0 && c == 0) continue;
                ReportElement blank = anchor.RowIndex < _table.HeaderRowCount
                    ? new LabelElement { Text = "" }
                    : new TextBoxElement { Expression = "" };
                cells.Add(new TablixCell(anchor.RowIndex + r, anchor.ColumnIndex + c, blank));
            }
        }
        return _table with { Cells = new(cells) };
    }
}
