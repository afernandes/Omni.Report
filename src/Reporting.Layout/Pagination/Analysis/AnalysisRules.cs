using NCalc.Extensions;
using Reporting.Data;
using Reporting.Expressions;
using Reporting.Elements;
using Reporting.Layout.Internal;

namespace Reporting.Layout.Pagination;

/// <summary>Rejects dependencies that cannot be evaluated before physical placement.</summary>
internal static class AnalysisRules
{
    internal static void Validate(ReportDefinition report, AnalysisProjection projection, ExpressionCompiler compiler, CancellationToken token)
    {
        var matrix = projection.MatrixId is { } id ? MatrixAnalysis.Resolve(report, id) : null;
        if (matrix is not null)
        {
            var expected = matrix.Project(projection.Name, projection.Rectangular, projection.GroupColumn);
            if (expected.DataSetName != projection.DataSetName || !expected.Columns.Select(c => (c.Expression, c.Type))
                .SequenceEqual(projection.Columns.Select(c => (c.Expression, c.Type))))
            {
                throw new InvalidOperationException("The matrix changed. Refresh the authorized analysis columns.");
            }
        }
        else if (report.DataSources.Count != 1 || projection.DataSetName != report.Detail.DataSetName ||
            projection.DataSetName != report.DataSources[0].Name || report.DataSources[0].Relations.Count > 0 ||
            report.Detail.SubDetails.Count > 0 ||
            DefinitionInspection.Walk(report, token).Any(item => item is TablixElement or SubreportElement))
        {
            throw new InvalidOperationException("Analysis requires a single bound detail dataset without nested regions.");
        }
        var sources = report.DataSources.Where(s => s.Name == projection.DataSetName ||
            s.Name == matrix?.Master?.ParentSource).ToArray();
        var fields = sources.SelectMany(s => s.Fields.Select(f => f.Name).Concat(s.CalculatedFields.Select(f => f.Name)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (matrix is not null)
        {
            Check(matrix.Matrix.PropertyExpressions.GetValueOrDefault("Visible"));
            Check(matrix.Band.PropertyExpressions.GetValueOrDefault("Visible"));
            foreach (var group in matrix.Matrix.RowGroups.Concat(matrix.Matrix.ColumnGroups)) Check(group.SortExpression);
        }
        foreach (var column in projection.Columns) Check(column.Expression);
        foreach (var source in sources)
        {
            foreach (var field in source.CalculatedFields) Check(field.Expression);
            Check(source.FilterExpression);
            foreach (var sort in source.SortExpressions) Check(sort.Expression);
        }
        foreach (var parameter in report.Parameters) Check(parameter.DefaultValueExpression);
        foreach (var variable in report.Variables) Check(variable.Expression);
        Check(report.Detail.FilterExpression);
        Check(report.Detail.PropertyExpressions.GetValueOrDefault("Visible"));
        foreach (var sort in report.Detail.SortExpressions) Check(sort.Expression);
        foreach (var group in report.Groups)
        {
            Check(group.GroupExpression);
            Check(group.FilterExpression);
            foreach (var sort in group.SortExpressions) Check(sort.Expression);
            foreach (var variable in group.Variables) Check(variable.Expression);
        }

        void Check(string? expression)
        {
            if (string.IsNullOrWhiteSpace(expression)) return;
            token.ThrowIfCancellationRequested();
            var parsed = compiler.Compile(expression);
            if (LayoutAggregateScope.RequiresPlacement(parsed.LogicalExpression!, _ => null) ||
                parsed.GetFunctionNames().Any(name => name.ToUpperInvariant() is
                    "PAGENUMBER" or "TOTALPAGES" or "LOOKUP" or "LOOKUPSET" or "MULTILOOKUP"))
            {
                throw new InvalidOperationException("Analysis cannot use page scopes or other datasets.");
            }
            foreach (var reference in parsed.GetParameterNames())
            {
                if (reference.ToUpperInvariant() is "PAGENUMBER" or "TOTALPAGES" ||
                    reference.StartsWith("Page.", StringComparison.OrdinalIgnoreCase) ||
                    reference.StartsWith("ReportItems.", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"'{reference}' requires a physical report page.");
                }
                if (!ExpressionRewriter.TrySplitScope(reference, out var scope, out var member)) continue;
                if (scope == "Parameters" && !report.Parameters.Any(p => p.Name.Equals(member, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException($"Unknown analysis parameter '{member}'.");
                }
                if (scope == "Variables" && !report.Variables.Concat(report.Groups.SelectMany(g => g.Variables))
                    .Any(v => v.Name.Equals(member, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException($"Unknown analysis variable '{member}'.");
                }
                if (scope == "Fields")
                {
                    var qualified = sources.FirstOrDefault(s => member.StartsWith(s.Name + ".", StringComparison.OrdinalIgnoreCase));
                    if (qualified is not null) member = member[(qualified.Name.Length + 1)..];
                    if (!fields.Contains(member)) throw new InvalidOperationException($"Unknown analysis field '{member}'.");
                }
            }
        }
    }
}
