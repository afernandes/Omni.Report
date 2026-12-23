using Reporting.Common;
using Reporting.Elements;
using Reporting.Layout.Internal;

namespace Reporting.Layout.Pagination;

internal sealed partial class PaginationSession
{
    // Bound warning storage independently of the number of detail records.
    private readonly Dictionary<(string Code, string Feature), PaginationDiagnostic> _renderDiagnostics = new();

    private bool _strictBarcodes;

    private static bool IsBarcodeDiagnostic(PaginationDiagnostic diagnostic) =>
        diagnostic.Code.StartsWith("GS1", StringComparison.Ordinal) || diagnostic.Code.StartsWith("BAR", StringComparison.Ordinal);

    private void RecordDiagnostic(PaginationDiagnostic diagnostic)
    {
        if (_strictBarcodes && IsBarcodeDiagnostic(diagnostic))
        {
            throw new InvalidDataException($"{diagnostic.Code} [{diagnostic.Feature}] {diagnostic.Message}");
        }
        _renderDiagnostics.TryAdd((diagnostic.Code, diagnostic.Feature), diagnostic);
    }

    private EquatableArray<PaginationDiagnostic> WithRenderDiagnostics(EquatableArray<PaginationDiagnostic> diagnostics) =>
        _renderDiagnostics.Count == 0 ? diagnostics : new(diagnostics.Concat(_renderDiagnostics.Values));

    // Shapes outside the supported flat-table and horizontal matrix layouts remain explicit.
    internal const string UnsupportedTablixRowsCode = "ORL025";

    /// <summary>Walks the definition and every subreport already resolved for this run, reporting content that
    /// would otherwise be dropped from the output without notice.</summary>
    private EquatableArray<PaginationDiagnostic> InspectLimitations(ReportDefinition definition)
    {
        var diagnostics = new List<PaginationDiagnostic>();
        var pending = new Queue<ReportDefinition>(new[] { definition }.Concat(_resolvedSubreports.Values.OfType<ReportDefinition>()));
        var seen = new HashSet<ReportDefinition>(ReferenceEqualityComparer.Instance);
        while (pending.TryDequeue(out var report))
        {
            if (!seen.Add(report)) continue;
            var detailMatrices = MasterMatrixScope.DetailMatrices(report.Detail.Elements)
                .ToHashSet<ReportElement>(ReferenceEqualityComparer.Instance);
            foreach (var value in DefinitionInspection.Walk(report, _cancellationToken, includeNestedReports: false))
            {
                if (value is SubreportElement { InlineDefinition: { } inline }) pending.Enqueue(inline);
                if (value is not TablixElement tablix) continue;
                if (!string.IsNullOrWhiteSpace(tablix.MasterRelation) &&
                    (!detailMatrices.Contains(tablix) || tablix.ResolveMasterRelation(report) is null))
                {
                    diagnostics.Add(new("ORL027", $"Tablix[{tablix.Name ?? tablix.Id}].MasterRelation",
                        $"Cannot bind relation '{tablix.MasterRelation}'. Place the matrix in Detail and select a unique relation from the detail dataset to the matrix dataset."));
                }
                InspectTablixLayout(tablix, diagnostics);
            }
        }
        return new(diagnostics.Distinct());
    }

    private void InspectTablixLayout(TablixElement tablix, List<PaginationDiagnostic> diagnostics)
    {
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
            return;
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
}
