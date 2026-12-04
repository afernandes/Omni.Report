using Reporting.Common;
using Reporting.Elements;
using Reporting.Layout.Internal;

namespace Reporting.Layout;

public sealed partial class ReportPaginator
{
    // Shapes outside the supported flat-table and horizontal matrix layouts remain explicit.
    internal const string UnsupportedTablixRowsCode = "ORL025";

    /// <summary>Walks the definition and every subreport already resolved for this run, reporting content that
    /// would otherwise be dropped from the output without notice.</summary>
    private EquatableArray<PaginationDiagnostic> InspectLimitations(ReportDefinition definition)
    {
        var diagnostics = new List<PaginationDiagnostic>();
        var definitions = new[] { definition }.Concat(_resolvedSubreports.Values.OfType<ReportDefinition>());
        foreach (var tablix in definitions.SelectMany(item => DefinitionInspection.Walk(item, _cancellationToken))
                     .OfType<TablixElement>().Distinct())
        {
            _cancellationToken.ThrowIfCancellationRequested();
            string name = string.IsNullOrWhiteSpace(tablix.Name) ? tablix.Id : tablix.Name;
            bool isMatrix = tablix.RowGroups.Count >= 1 && tablix.ColumnGroups.Count >= 1;
            if (!isMatrix)
            {
                var template = new FlatTablixTemplate(tablix);
                if (template.HasInvalidRows)
                {
                    diagnostics.Add(new(UnsupportedTablixRowsCode, $"Tablix[{name}].TemplateRows",
                        $"Check the declared header and detail row counts of '{name}'. Cells outside the template are skipped."));
                }
                if (template.HasInvalidSpans)
                {
                    diagnostics.Add(new(UnsupportedTablixRowsCode, $"Tablix[{name}].RowSpan",
                        $"Cells in '{name}' must have positive spans and fit inside one template block without overlapping."));
                }
                continue;
            }
            if (tablix.Cells.Any(cell => cell.RowSpan > 1))
            {
                diagnostics.Add(new(UnsupportedTablixRowsCode, $"Tablix[{name}].RowSpan",
                    $"Matrix '{name}' does not support vertical cell merges."));
            }
            var measures = tablix.GetMeasureCells();
            foreach (var measure in measures)
            {
                if (measure.Content is TextBoxElement textBox && !_evaluator.ParseMeasureExpression(textBox.Expression).IsSupported)
                {
                    diagnostics.Add(new("ORL026", $"Tablix[{name}].Measures[{measure.ColumnIndex}]",
                        $"The expression '{textBox.Expression}' uses syntax or an aggregate outside the supported " +
                        "matrix operations (sum and count per intersection). Check the result of legacy evaluation."));
                }
            }
            var corner = tablix.Cells.LastOrDefault(c => c.RowIndex == 0 && c.ColumnIndex == 0);
            int ignored = tablix.Cells.Count(c => c.Content is not null) - measures.Count
                - (corner?.Content is LabelElement ? 1 : 0);
            if (ignored > 0)
            {
                diagnostics.Add(new(UnsupportedTablixRowsCode, $"Tablix[{name}].MatrixCells",
                    $"Matrix '{name}' skips {ignored} {(ignored == 1 ? "cell" : "cells")}. Horizontal measures " +
                    "occupy consecutive columns in the first body row. Irregular layouts retain the first body text box."));
            }
        }
        return new(diagnostics);
    }
}
