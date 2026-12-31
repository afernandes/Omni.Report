using System.Runtime.CompilerServices;
using Reporting.DataSources;
using Reporting.Elements;
using Reporting.Expressions;
using NCalc.Extensions;
using Reporting.Layout.Internal;

namespace Reporting.Layout.Pagination;

internal sealed partial class PaginationSession
{
    // Only functions known to depend on their arguments and culture can run without row history.
    private static readonly HashSet<string> SequentialFunctions = new(StringComparer.OrdinalIgnoreCase)
    {
        "Abs", "Coalesce", "Concat", "Format", "FormatCurrency", "FormatNumber", "IIf",
        "IsNothing", "IsNull", "Len", "Lower", "Round", "Trim", "Upper",
        "Tr", "ReportLanguage", "ReportCulture"
    };

    private IReportDataSource? TryGetSequentialSource(PaginationRequest request, SequentialGroupPlan? groupPlan = null)
    {
        if (_watermarks?.RequiresTotalPages == true && request.WatermarkStorage is null) return null;
        // A verified page decoration cannot affect row history or geometry.
        var definition = request.Definition.Watermarks is null
            ? request.Definition : request.Definition with { Watermarks = null };
        var detail = definition.Detail;
        if ((definition.Groups.Count > 0 && groupPlan is null) || detail.SubDetails.Count > 0 || definition.DataSources.Count > 1 ||
            detail.SortExpressions.Count > 0 || !string.IsNullOrEmpty(detail.FilterExpression) ||
            UsesLastPageGating(definition) || detail.DataSetName is not { } name ||
            !request.DataSources.TryGet(name, out var source))
        {
            return null;
        }

        var primary = definition.DataSources.FirstOrDefault();
        if (primary is not null && (primary.SortExpressions.Count > 0 || primary.Relations.Count > 0 ||
            !string.IsNullOrEmpty(primary.FilterExpression)))
        {
            return null;
        }

        // Include nested styles, actions, variables and text runs in the dependency check.
        foreach (var value in DefinitionInspection.Walk(definition, _cancellationToken))
        {
            if (value is string text && RequiresRowSnapshot(text, groupPlan)) return null;
            if (value is ReportElement and not (TextBoxElement or LabelElement or LineElement or
                RectangleElement or EllipseElement or ImageElement or BarcodeElement))
            {
                return null;
            }
        }
        if (DefinitionInspection.Walk(definition).OfType<string>().Any(ReferencesPageTotal) || RequiredSources(request).Any(required =>
            !string.Equals(required, name, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        return source;
    }

    private bool RequiresRowSnapshot(string text, SequentialGroupPlan? groupPlan)
    {
        if (!text.Contains('(')) return false;
        string expression = text;
        if (TemplateRenderer.HasPlaceholders(text) && !TemplateRenderer.TryGetSingleValue(text, out expression, out _))
        {
            // The renderer evaluates each placeholder even when the surrounding literal is quoted.
            return groupPlan?.TryRegisterTemplate(text) != true;
        }
        if (groupPlan?.TryRegister(expression) == true) return false;
        try
        {
            return _compiler.Compile(expression).GetFunctionNames().Any(name => !SequentialFunctions.Contains(name));
        }
        catch (Exception error) when (error is ExpressionParseException or ArgumentException)
        {
            // A mixed template or unfamiliar expression stays on the full evaluation path.
            return true;
        }
    }

    private async IAsyncEnumerable<IterationRow> ReadSequentialRows(IReportDataSource source,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var operation = Reporting.Diagnostics.ReportTelemetry.Start("data", cancellationToken);
        await foreach (var record in source.ReadAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Reporting.Diagnostics.ReportTelemetry.RecordRows(1);
            _budget.SourceRow();
            _budget.IterationRow();
            yield return new IterationRow(record.ToKeyValuePairs().ToList());
        }
        operation.Complete();
    }
}
