using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Layout;
using Reporting.Metadata;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private async Task OpenMeasureEditor(int index)
    {
        await OpenExpressionEditor();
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
        return SourceForBand(band);
    }

    private string? SourceForBand(BandViewModel? band)
    {
        var detail = State.Report.Bands.FirstOrDefault(b => b.Kind == DesignerBandKind.Detail);
        if (band?.Kind == DesignerBandKind.SubDetail)
            return State.Relations.FirstOrDefault(r => r.Name == band.DataMember)?.ChildSource ?? band.DataMember;
        if (band?.Kind == DesignerBandKind.Detail && State.Relations.Count > 0 && !State.Report.Bands.Any(b => b.Kind == DesignerBandKind.SubDetail)
            && !State.Report.AllElements().Any(e => e.TablixIsMatrix && BandFor(e) == detail))
        {
            return State.Relations.FirstOrDefault(r => r.ParentSource == detail?.DataSetName)?.ChildSource ?? detail?.DataSetName;
        }
        return detail?.DataSetName;
    }

    private readonly ExpressionCompiler _bindingCompiler = new();
    private IReadOnlyList<LayoutExpressionDiagnostic>? _layoutDiagnostics;

    private IReadOnlyList<LayoutExpressionDiagnostic> LayoutDiagnostics => _layoutDiagnostics ??=
        new LayoutExpressionValidator(PreviewDefinition(), BindingParameterOverrides(), _bindingCompiler).Validate().ToArray();

    private IEnumerable<string> ExpressionProblems()
    {
        foreach (var message in State.Report.AllElements().SelectMany(ElementProblems)) yield return message;
        foreach (var error in LayoutDiagnostics) yield return error.Format(key => T(key));
    }

    private IReadOnlyDictionary<string, object?> BindingParameterOverrides()
        => _paramValues.Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => (object?)pair.Value);

    private string? ValidateEditedBinding(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) return null;
        var path = _bindingPath;
        if (path is not null && _bindingBand is null && _componentEdit is null && State.SelectedElements.Count > 1)
        {
            foreach (var candidate in State.SelectedElements)
            {
                if (candidate.Bindings.FindConflict(path) is { } other)
                {
                    return T("The binding for {0} conflicts with {1}. Remove the existing binding first.", path, other);
                }
            }
        }
        if (_bindingBand is null && path is not null && (_componentEdit?.Draft ?? PropertyTarget) is { } element &&
            element.Bindings.FindConflict(path) is { } conflict)
        {
            return T("The binding for {0} conflicts with {1}. Remove the existing binding first.", path, conflict);
        }
        if (_bindingBand is null && _componentEdit is null && ActiveGrid is { Targets.Count: > 0 } grid)
        {
            foreach (var cell in grid.Targets)
            {
                if (path is not null && cell.Bindings.FindConflict(path) is { } other)
                    return T("The binding for {0} conflicts with {1}. Remove the existing binding first.", path, other);
            }
            return ExpressionValidator.Validate(expression, State.DataSources, State.Parameters,
                T, true, SourceFor(grid.Owner, true), ActiveFunctions);
        }
        var definition = PreviewDefinition();
        // A named text box can be referenced by another box. Check the graph with the draft value installed.
        if (path is null && State.SelectedElement is { Kind: DesignerElementKind.TextBox } selected)
        {
            var copy = ReportDefinitionViewModel.FromDefinition(definition);
            copy.AllElements().Single(e => e.Id == selected.Id).Expression = expression;
            definition = copy.Build(State.DataSources, State.Relations, State.Parameters, State.Variables);
        }
        var validator = new LayoutExpressionValidator(definition, BindingParameterOverrides(), _bindingCompiler);
        if (path is not null && _bindingBand is null && _componentEdit is null && State.SelectedElements.Count > 1)
        {
            foreach (var candidate in State.SelectedElements)
            {
                var owner = validator.Targets.FirstOrDefault(t => t.Owner is ReportElement e && e.Id == candidate.Id);
                if (owner is null || ReportPropertyPath.Find(owner.Owner.GetType(), path) is not { } binding)
                {
                    return T("Property unavailable for this selection.");
                }
                var problem = validator.Validate(owner.Name + "." + path, expression, binding.Phase, owner.Source);
                if (problem is not null) return problem.Format(key => T(key));
                var invalid = ExpressionValidator.Validate(expression, State.DataSources, State.Parameters,
                    T, true, SourceFor(candidate, false), ActiveFunctions);
                if (invalid is not null) return invalid;
            }
            return null;
        }
        LayoutExpressionTarget? target;
        if (_bindingBand is { } band)
        {
            int index = State.Report.Bands.Where(b => b.Kind == band.Kind).TakeWhile(b => b != band).Count();
            target = validator.Targets.Where(t => t.Owner switch
            {
                Reporting.Bands.DetailBand => band.Kind == DesignerBandKind.Detail,
                Reporting.Bands.SubDetailBand => band.Kind == DesignerBandKind.SubDetail,
                Reporting.Bands.ReportBand section => section.Kind.ToString() == band.Kind.ToString()
                    && !t.Name.StartsWith("SubDetail[", StringComparison.Ordinal),
                _ => false
            }).ElementAtOrDefault(index);
        }
        else
        {
            target = validator.Targets.FirstOrDefault(t => t.Owner is ReportElement e && e.Id == State.SelectedElement?.Id);
        }
        if (target is null) return null;
        if (path is null && target.Owner is TextBoxElement box)
        {
            return validator.ValidateText(target.Name + ".Expression", expression, LayoutExpressionValidator.TextPhase(box), target.Source)
                ?.Format(key => T(key));
        }
        if (path is null || ReportPropertyPath.Find(target.Owner.GetType(), path) is not { } descriptor) return null;
        return validator.Validate(target.Name + "." + path, expression, descriptor.Phase, target.Source)?.Format(key => T(key));
    }

    private string? FirstProblem(ElementViewModel element) => LayoutDiagnostics.FirstOrDefault(diagnostic =>
        diagnostic.Property.StartsWith((element.Name ?? element.Id) + ".", StringComparison.Ordinal))?.Format(key => T(key))
        ?? ElementProblems(element).FirstOrDefault();

    private IEnumerable<string> ElementProblems(ElementViewModel element)
    {
        var name = element.Name ?? (element.Kind == DesignerElementKind.External ? element.KindLabel : ToolboxCatalog.For(element.Kind).Label);
        var source = SourceFor(element, false);
        string? Check(string value, bool formula, string? currentSource) =>
            ExpressionValidator.Validate(value, State.DataSources, State.Parameters, T, formula, currentSource, ActiveFunctions);

        if (Check(element.Expression, false, source) is { } error) yield return $"{name}: {error}";
        foreach (var (path, value) in element.PropertyExpressions)
        {
            if (Check(value, true, source) is { } propertyError)
                yield return $"{name}.{path}: {propertyError}";
        }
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
        var registry = BuildRuntimeRegistry();
        var copy = ReportDefinitionViewModel.FromDefinition(PreviewDefinition());
        var cell = _bindingBand is null && _componentEdit is null && PropertyTarget?.CellOwner is not null
            ? PropertyTarget : null;
        var measureIndex = _measureIndex;
        if (cell?.CellOwner is { TablixIsMatrix: true } matrix && _bindingPath is null)
        {
            int index = matrix.MatrixMeasures.ToList().FindIndex(c => ReferenceEquals(c.Content, cell.CellSource));
            if (index >= 0) measureIndex = index;
        }
        bool testHeight = _bindingBand?.Kind == DesignerBandKind.Detail && _bindingPath == nameof(Reporting.Bands.DetailBand.Height);
        ElementViewModel? target = null;
        if (_bindingBand is { } band)
        {
            var copyBand = copy.Bands[State.Report.Bands.IndexOf(band)];
            if (testHeight)
            {
                copyBand.SetExpression(nameof(Reporting.Bands.DetailBand.Height), expression);
            }
            else
            {
                // A zero-size probe needs an emitted band, including when testing its visibility itself.
                copyBand.BandVisible = true;
                copyBand.BandVisibleExpr = null;
                target = new ElementViewModel(DesignerElementKind.Label, Guid.NewGuid().ToString("N"));
                copyBand.AddElement(target);
            }
        }
        else
        {
            var selected = State.SelectedElement ?? throw new InvalidOperationException(T("Select an element to test its expression."));
            target = copy.AllElements().Single(e => e.Id == selected.Id);
            if (_componentEdit is not null) target.LoadFrom(_componentEdit.Draft.ToElement());
            if (measureIndex is int measure)
            {
                target.SetMatrixMeasure(measure, expression: expression);
            }
            else if (cell is not null)
            {
                // Keep cell bindings off the table during a test run.
                target = ElementViewModel.FromElement(cell.ToElement());
            }
            else if (_bindingPath == nameof(ReportElement.Visible))
            {
                target.IsVisible = true;
                target.SetPropertyExpression(nameof(ReportElement.Visible), null);
            }
            else if (_bindingPath is { } path)
            {
                target.SetPropertyExpression(path, expression);
            }
            else if (target.Kind == DesignerElementKind.Label)
            {
                target.Text = expression;
            }
            else
            {
                target.Expression = expression;
            }
        }
        var definition = copy.Build(State.DataSources, State.Relations, State.Parameters, State.Variables);
        var parameters = CoerceParameterValues();
        var source = _bindingBand is not null ? SourceForBand(_bindingBand) : SourceFor(measureIndex.HasValue ? target : State.SelectedElement, measureIndex.HasValue || cell is not null);
        bool template = _bindingPath is null && !measureIndex.HasValue &&
            ExpressionValidator.IsTextTemplate(expression);
        bool unavailable = source is not null && !registry.TryGet(source, out _);
        if (measureIndex.HasValue && target is { TablixMasterRelation.Length: > 0 } &&
            definition.Detail.DataSetName is { } master && !registry.TryGet(master, out _))
        {
            unavailable = true;
        }
        if (unavailable)
        {
            using var simulatedRun = OpenScriptRun(definition, cancellationToken);
            var messages = definition.BindMessages(PreviewContentLanguage);
            Func<string, object?[], object?>? fallback = simulatedRun is null
                ? ScriptResolver(definition, null)
                : (name, values) => simulatedRun.Invoke(name, values, messages);
            var compiler = new ExpressionCompiler();
            var evaluator = new ExpressionEvaluator(compiler)
            {
                Messages = messages,
                CodeFunctionResolver = ActiveFunctions?.CreateResolver(fallback, messages) ?? fallback
            };
            var heightBinding = testHeight ? DetailHeightExpression.Prepare(expression, compiler, definition, parameters) : null;
            if (target?.Kind == DesignerElementKind.Label && _bindingPath is null)
            {
                return new ExpressionTestResult([source ?? ""], expression, false, false) { IsSimulated = true };
            }
            bool requiresLayout = measureIndex.HasValue;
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
            var culture = messages.Culture;
            var context = new ReportExpressionContext(evaluator, culture) { ReportName = definition.Name };
            foreach (var (name, value) in parameters) context.ParametersStore.Set(name, value);
            var fields = State.DataSources.FirstOrDefault(s => s.Name == source)?.Fields;
            if (fields is not null)
            {
                var row = fields.ToDictionary(f => f.Name, SampleValue);
                context.SetCurrentRow(row);
                context.SetSourceCurrentRow(source!, row);
            }
            if (heightBinding is not null)
            {
                var height = heightBinding.Evaluate(evaluator, context);
                return new ExpressionTestResult([source ?? ""], string.Format(context.Culture, "{0:0.##} mm", height.ToMm()), false, false) { IsSimulated = true };
            }
            object? raw;
            string? format = _bindingPath is null ? target?.ToElement().Style.Format : null;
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

        using var scripts = OpenScriptRun(definition, cancellationToken);
        var request = new PaginationRequest
        {
            Language = PreviewContentLanguage,
            Definition = definition,
            ScriptRun = scripts,
            ReportScriptResolver = ScriptResolver(definition, scripts),
            DataSources = registry,
            Functions = ActiveFunctions,
            Limits = PreviewLimits,
            Parameters = parameters
        };
        var paginator = new ReportPaginator
        {
            MapShapes = Services.GetService(typeof(Reporting.Maps.MapShapeCatalog)) as Reporting.Maps.MapShapeCatalog
        };
        if (testHeight) return await paginator.TestDetailHeightAsync(request, record, cancellationToken);
        return await paginator.TestExpressionAsync(request, cell?.CellOwner?.Id ?? target!.Id, expression, record,
            template, measureIndex, cancellationToken, useElementFormat: _bindingPath is null);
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

    // Design-time check of every element's expression template (brace balance, unknown fields and parameters) -
    // the same rules as the status bar's error count, listed per element so the author can find each one.
    private void ValidateExpressions()
    {
        var problems = ExpressionProblems().ToList();
        _alert = problems.Count == 0
            ? new(T("Validation"), T("No errors found in element expressions."), IsError: false)
            : new(T("Validation"), T("Invalid expressions ({0}):", problems.Count), problems);
    }
}
