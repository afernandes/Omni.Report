using Reporting.Elements;
using Reporting.Metadata;
using Reporting.Styling;

namespace Reporting.CodeFirst;

public sealed partial class TablixBuilder
{
    private readonly List<(int Row, int Column, Func<ReportElement, ReportElement> Apply)> _cellChanges = [];

    /// <summary>Set the literal style of a zero-based template anchor, preserving expressions.</summary>
    public TablixBuilder StyleCell(int row, int column, Style style)
    {
        ArgumentNullException.ThrowIfNull(style);
        _cellChanges.Add((row, column, content => content with { Style = style }));
        return this;
    }

    /// <summary>Bind a style property on a zero-based template anchor to its record or measure value.</summary>
    public TablixBuilder BindCell(int row, int column, string propertyPath, string expression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        _cellChanges.Add((row, column, content =>
        {
            if (!propertyPath.StartsWith("Style.", StringComparison.Ordinal) ||
                ReportPropertyPath.Find(content.GetType(), propertyPath) is null)
            {
                throw new ArgumentException($"Unknown cell style property '{propertyPath}'.", nameof(propertyPath));
            }
            if (PropertyBindingPaths.FindConflict(content.PropertyExpressions.Keys, propertyPath) is { } conflict)
            {
                throw new ArgumentException($"The binding for '{propertyPath}' conflicts with '{conflict}'.", nameof(propertyPath));
            }
            return content with { PropertyExpressions = content.PropertyExpressions.SetItem(propertyPath, expression) };
        }
        ));
        return this;
    }

    private TablixElement ApplyCellChanges(TablixElement table)
    {
        if (_cellChanges.Count == 0) return table;
        var cells = table.Cells.ToArray();
        foreach (var (row, column, apply) in _cellChanges)
        {
            int index = Array.FindIndex(cells, c => c.RowIndex == row && c.ColumnIndex == column);
            if (index < 0 || cells[index].Content is not { } content)
            {
                throw new InvalidOperationException($"No cell content at anchor ({row}, {column}).");
            }
            cells[index] = cells[index] with { Content = apply(content) };
        }
        return table with { Cells = new(cells) };
    }
}
