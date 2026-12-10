using System.Globalization;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Layout;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private void OpenMeasureEditor(int index)
    {
        OpenExpressionEditor();
        _measureIndex = index;
    }

    private BandViewModel? BandFor(ElementViewModel? element)
    {
        if (element is null) return null;
        while (element.ParentElement is { } parent) element = parent;
        return State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(element));
    }

    private string? SourceFor(ElementViewModel? element, bool measure)
    {
        if (element is null) return null;
        var band = BandFor(element);
        var detail = State.Report.Bands.FirstOrDefault(b => b.Kind == DesignerBandKind.Detail);
        if (measure)
        {
            if (!string.IsNullOrWhiteSpace(element.TablixDataSet)) return element.TablixDataSet;
            var relation = State.Relations.FirstOrDefault(r => r.Name == element.TablixMasterRelation);
            return relation?.ChildSource ?? detail?.DataSetName ?? State.DataSources.FirstOrDefault()?.Name;
        }
        if (band?.Kind == DesignerBandKind.SubDetail)
            return State.Relations.FirstOrDefault(r => r.Name == band.DataMember)?.ChildSource ?? band.DataMember;
        if (band?.Kind == DesignerBandKind.Detail && State.Relations.Count > 0 && !State.Report.Bands.Any(b => b.Kind == DesignerBandKind.SubDetail)
            && !State.Report.AllElements().Any(e => e.TablixIsMatrix && BandFor(e) == detail))
        {
            return State.Relations.FirstOrDefault(r => r.ParentSource == detail?.DataSetName)?.ChildSource ?? detail?.DataSetName;
        }
        return detail?.DataSetName;
    }

    private IEnumerable<string> ExpressionProblems() => State.Report.AllElements().SelectMany(ElementProblems);

    private string? FirstProblem(ElementViewModel element) => ElementProblems(element).FirstOrDefault();

    private IEnumerable<string> ElementProblems(ElementViewModel element)
    {
        var name = element.Name ?? ToolboxCatalog.For(element.Kind).Label;
        var source = SourceFor(element, false);
        string? Check(string value, bool formula, string? currentSource) =>
            ExpressionValidator.Validate(value, State.DataSources, State.Parameters, T, formula, currentSource, ActiveFunctions);

        if (Check(element.Expression, false, source) is { } error) yield return $"{name}: {error}";
        foreach (var (path, value) in element.PropertyExpressions)
        {
            if (Check(value, true, source) is { } propertyError)
                yield return $"{name}.{path}: {propertyError}";
        }
        if (!string.IsNullOrWhiteSpace(element.VisibleExpr) && Check(element.VisibleExpr, true, source) is { } visibilityError)
            yield return $"{name}.Visible: {visibilityError}";
        if (!element.TablixIsMatrix) yield break;
        foreach (var cell in element.MatrixMeasures)
        {
            if (cell.Content is TextBoxElement box && Check(box.Expression, true, SourceFor(element, true)) is { } measureError)
                yield return $"{name} · {cell.MeasureTitle ?? box.Name}: {measureError}";
        }
    }

    private async Task<ExpressionTestResult> TestEditedExpressionAsync(string expression, int record,
        CancellationToken cancellationToken)
    {
        var element = State.SelectedElement ?? throw new InvalidOperationException(T("Select an element to test its expression."));
        var registry = BuildRuntimeRegistry();
        var definition = State.BuildDefinition();
        var parameters = CoerceParameterValues();
        var source = SourceFor(element, _measureIndex.HasValue);
        bool template = _bindingPath is null && !_measureIndex.HasValue &&
            ExpressionValidator.IsTextTemplate(expression);
        bool unavailable = source is not null && !registry.TryGet(source, out _);
        if (_measureIndex.HasValue && element.TablixMasterRelation.Length > 0 &&
            definition.Detail.DataSetName is { } master && !registry.TryGet(master, out _))
        {
            unavailable = true;
        }
        if (unavailable)
        {
            var evaluator = new ExpressionEvaluator { CodeFunctionResolver = ActiveFunctions?.CreateResolver() };
            if (element.Kind == DesignerElementKind.Label && _bindingPath is null)
            {
                return new ExpressionTestResult([source ?? ""], expression, false, false) { IsSimulated = true };
            }
            bool requiresLayout = _measureIndex.HasValue;
            if (template)
            {
                TemplateRenderer.VisitExpressions(expression, (start, length) =>
                    requiresLayout |= evaluator.RequiresReportContext(expression.Substring(start, length)));
            }
            else
            {
                requiresLayout |= evaluator.RequiresReportContext(expression);
            }
            if (requiresLayout)
                throw new InvalidOperationException(T("This expression requires the report data and pagination context."));
            CultureInfo? culture = null;
            if (definition.Metadata.TryGetValue("Language", out var language))
            {
                try { culture = CultureInfo.GetCultureInfo(language, predefinedOnly: true); }
                catch (CultureNotFoundException) { }
            }
            var context = new ReportExpressionContext(evaluator, culture) { ReportName = definition.Name };
            foreach (var (name, value) in parameters) context.ParametersStore.Set(name, value);
            var fields = State.DataSources.FirstOrDefault(s => s.Name == source)?.Fields;
            if (fields is not null)
            {
                var row = fields.ToDictionary(f => f.Name, SampleValue);
                context.SetCurrentRow(row);
                context.SetSourceCurrentRow(source!, row);
            }
            object? raw;
            string? format = _bindingPath is null ? element.ToElement().Style.Format : null;
            if (template && TemplateRenderer.TryGetSingleValue(expression, out var single, out var inlineFormat))
            {
                raw = evaluator.Evaluate(single, context);
                format = inlineFormat ?? format;
            }
            else
            {
                raw = template ? new TemplateRenderer(evaluator).Render(expression, context) : evaluator.Evaluate(expression, context);
            }
            var valueText = raw is null or DBNull ? null : ValueFormatter.Format(raw, format, context.Culture);
            return new ExpressionTestResult([source ?? ""], valueText, false, false) { IsSimulated = true };
        }

        // Apply the draft to an isolated definition so that layout measures the text being tested.
        var copy = ReportDefinitionViewModel.FromDefinition(definition);
        var target = copy.AllElements().Single(e => e.Id == element.Id);
        if (_measureIndex is int measure) target.SetMatrixMeasure(measure, expression: expression);
        else if (_bindingPath is { } path) target.SetPropertyExpression(path, expression);
        else if (element.Kind == DesignerElementKind.Label) target.Text = expression;
        else target.Expression = expression;
        var request = new PaginationRequest
        {
            Definition = copy.Build(State.DataSources, State.Relations, State.Parameters, State.Variables),
            DataSources = registry,
            Functions = ActiveFunctions,
            Limits = PreviewLimits,
            Parameters = parameters
        };
        return await new ReportPaginator().TestExpressionAsync(request, target.Id, expression, record,
            template, _measureIndex, cancellationToken, useElementFormat: _bindingPath is null);
    }

    private static object? SampleValue(DesignerField field)
    {
        if (!string.IsNullOrEmpty(field.Sample))
        {
            try { return ParameterValueConverter.Parse(field.Sample, field.Type); }
            catch (FormatException) { }
        }
        return field.Type switch
        {
            DesignerFieldType.Number => 42,
            DesignerFieldType.Money => 1234.56m,
            DesignerFieldType.Date => DateTimeOffset.UtcNow.UtcDateTime.Date,
            DesignerFieldType.Bool => true,
            _ => field.Name
        };
    }
}
