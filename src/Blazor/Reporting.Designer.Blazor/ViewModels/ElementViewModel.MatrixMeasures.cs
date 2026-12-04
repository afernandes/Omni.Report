using Reporting.Common;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.ViewModels;

public sealed partial class ElementViewModel
{
    public IReadOnlyList<TablixCell> MatrixMeasures => Src<TablixElement>()?.GetMeasureCells() ?? [];

    public bool CanEditMatrixMeasures => Src<TablixElement>() is { } matrix &&
        matrix.Cells.Where(c => c.RowIndex >= 1 && c.ColumnIndex >= 1).OrderBy(c => c.ColumnIndex)
            .Select((c, i) => c is { RowIndex: 1, RowSpan: 1, ColumnSpan: 1, Content: TextBoxElement }
                && c.ColumnIndex == i + 1).All(valid => valid);

    public void AddMatrixMeasure() => EditMeasures(cells => cells.Add(new TablixCell(1, cells.Count + 1,
        new TextBoxElement { Expression = "Sum(Fields.Value)" }) { MeasureTitle = $"Measure {cells.Count + 1}" }));

    public void SetMatrixMeasure(int index, string? title = null, string? expression = null, string? format = null) =>
        EditMeasures(cells =>
        {
            var cell = cells[index];
            var text = (TextBoxElement)cell.Content!;
            cells[index] = cell with
            {
                MeasureTitle = title is null ? cell.MeasureTitle : string.IsNullOrWhiteSpace(title) ? null : title,
                Content = text with
                {
                    Expression = expression ?? text.Expression,
                    Style = format is null ? text.Style : text.Style with { Format = string.IsNullOrWhiteSpace(format) ? null : format },
                },
            };
        });

    public void MoveMatrixMeasure(int index, int destination) => EditMeasures(cells =>
    {
        var cell = cells[index];
        cells.RemoveAt(index);
        cells.Insert(destination, cell);
    });

    public void RemoveMatrixMeasure(int index) => EditMeasures(cells => cells.RemoveAt(index));

    private void EditMeasures(Action<List<TablixCell>> edit)
    {
        if (!CanEditMatrixMeasures) return;
        Mutate<TablixElement>(matrix =>
        {
            var measures = matrix.GetMeasureCells().ToList();
            edit(measures);
            var cells = matrix.Cells.Where(c => c.RowIndex < 1 || c.ColumnIndex < 1)
                .Concat(measures.Select((cell, i) => cell with { ColumnIndex = i + 1 }));
            return matrix with { Cells = new EquatableArray<TablixCell>(cells) };
        });
    }
}
