using NCalc.Extensions;
using Reporting.Bands;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Metadata;
using Reporting.Parameters;

namespace Reporting.Expressions;

/// <summary>Checks declarative bindings without evaluating user functions or opening data sources.</summary>
public sealed class LayoutExpressionValidator
{
    private readonly ReportDefinition _report;
    private readonly IReadOnlyDictionary<string, object?> _parameters;
    private readonly ExpressionCompiler _compiler;
    private readonly LayoutExpressionTarget[] _targets;
    private readonly Dictionary<string, LayoutExpressionTarget> _namedText;
    private readonly Dictionary<string, LayoutExpressionTarget> _owners = new(StringComparer.Ordinal);

    /// <summary>The owners and row sources used by the validator, in report order.</summary>
    public IReadOnlyList<LayoutExpressionTarget> Targets { get; }

    /// <summary>Creates a validator for one definition and one set of host parameter overrides.</summary>
    public LayoutExpressionValidator(ReportDefinition report, IReadOnlyDictionary<string, object?> parameters, ExpressionCompiler compiler)
    {
        _report = report;
        _parameters = parameters;
        _compiler = compiler;
        _targets = LayoutExpressionTarget.Enumerate(report).ToArray();
        Targets = Array.AsReadOnly(_targets);
        _namedText = new(StringComparer.OrdinalIgnoreCase);
        foreach (var target in _targets)
        {
            _owners.TryAdd(target.Name, target);
            if (target.Owner is TextBoxElement or LabelElement && ((ReportElement)target.Owner).Name is { Length: > 0 } name)
            {
                _namedText.TryAdd(name, target);
            }
        }
    }

    /// <summary>Checks active bindings and parameter defaults. A fixed label sheet keeps its flow height dormant.</summary>
    public IEnumerable<LayoutExpressionDiagnostic> Validate(CancellationToken token = default)
    {
        var verified = new HashSet<(LayoutExpressionDependency Node, int GroupCount)>();
        foreach (var target in _targets)
        {
            token.ThrowIfCancellationRequested();
            var bindings = target.Bindings;
            if (target.Owner is IRotationTarget text && text.GetRotationError(beforeEvaluation: true) is { } reason)
            {
                yield return new LayoutExpressionDiagnostic(target.Name + ".Angle",
                    ReportEvaluationPhase.Layout, "InvalidRotation", [reason]);
            }
            foreach (var (path, formula) in bindings)
            {
                if (target.Owner is DetailBand && path == nameof(DetailBand.Height) && _report.PageSetup.Labels is not null) continue;
                var descriptor = ReportPropertyPath.Find(target.Owner.GetType(), path);
                if (descriptor is null) continue;
                if (FindBoundAncestor(bindings, path) is { } conflict)
                {
                    yield return new LayoutExpressionDiagnostic(target.Name + "." + path, descriptor.Phase, "BindingConflict", [path, conflict]);
                    continue;
                }
                var error = CheckGraph(target.Name + "." + path, formula, descriptor.Phase, target.Source, target.GroupCount, token, verified);
                if (error is not null) yield return error;
            }
            var bandRules = target.Owner switch
            {
                IBand band => band.ConditionalFormats,
                SubDetailBand sub => sub.ConditionalFormats,
                _ => default
            };
            for (int i = 0; i < bandRules.Count; i++)
            {
                var rule = bandRules[i];
                if (!rule.Enabled) continue;
                var error = CheckGraph($"{target.Name}.ConditionalFormats[{i}].Condition", rule.Condition,
                    ReportEvaluationPhase.Drawing, target.Source, target.GroupCount, token, verified);
                if (error is not null) yield return error;
            }
            if (target.Owner is ReportElement visual)
            {
                bool measuresText = visual is TextBoxElement measured && TextPhase(measured) == ReportEvaluationPhase.Layout;
                bool mayWrap = visual.Style.WordWrap;
                bool mayNotWrap = !mayWrap || visual.Style.BasedOn is not null;
                if (visual.PropertyExpressions.ContainsKey("Style") || visual.PropertyExpressions.ContainsKey("Style.WordWrap"))
                {
                    mayWrap = mayNotWrap = true;
                }
                for (int i = 0; i < visual.ConditionalFormats.Count; i++)
                {
                    var rule = visual.ConditionalFormats[i];
                    if (!rule.Enabled) continue;
                    var style = rule.Style;
                    bool changesTextSize = style.Font is not null || style.Padding is not null || style.Format is not null
                        || style.BasedOn is not null || (style.Reset & (Styling.StyleReset.Font | Styling.StyleReset.Padding | Styling.StyleReset.Format)) != 0
                        || (style.LocalWordWrap is { } wrap && (wrap ? mayNotWrap : mayWrap));
                    var phase = measuresText && changesTextSize ? ReportEvaluationPhase.Layout : ReportEvaluationPhase.Drawing;
                    var error = CheckGraph($"{target.Name}.ConditionalFormats[{i}].Condition", rule.Condition, phase, target.Source,
                        target.GroupCount, token, verified);
                    if (error is not null) yield return error;
                    mayWrap |= style.LocalWordWrap == true || style.BasedOn is not null;
                    mayNotWrap |= style.LocalWordWrap == false || style.BasedOn is not null;
                }
            }
            if (target.Owner is TextBoxElement box)
            {
                var phase = TextPhase(box);
                foreach (var value in TextValues(box))
                {
                    if (phase == ReportEvaluationPhase.Drawing && !value.Contains("ReportItems.", StringComparison.OrdinalIgnoreCase)) continue;
                    var error = ValidateText(target.Name + ".Expression", value, phase, target.Source, token);
                    if (error is not null) yield return error;
                }
            }
        }
        foreach (var parameter in _report.Parameters)
        {
            if (ParameterFormula(parameter) is not { } expression) continue;
            var error = CheckGraph("Parameters." + parameter.Name, expression, ReportEvaluationPhase.Preparation, null, 0, token, verified);
            if (error is not null) yield return error;
        }
        foreach (var variable in _report.Variables)
        {
            if (string.IsNullOrWhiteSpace(variable.Expression)) continue;
            var phase = variable.Scope == VariableScope.Report ? ReportEvaluationPhase.ReportData : ReportEvaluationPhase.Instance;
            var error = CheckGraph("Variables." + variable.Name, variable.Expression, phase, _report.Detail.DataSetName,
                variable.Scope == VariableScope.Report ? 0 : _report.Groups.Count, token, verified);
            if (error is not null) yield return error;
        }
        for (int index = 0; index < _report.Groups.Count; index++)
        {
            foreach (var variable in _report.Groups[index].Variables)
            {
                if (string.IsNullOrWhiteSpace(variable.Expression)) continue;
                var error = CheckGraph("Variables." + variable.Name, variable.Expression, ReportEvaluationPhase.Instance,
                    _report.Detail.DataSetName, index + 1, token, verified);
                if (error is not null) yield return error;
            }
        }
        foreach (var data in _report.DataSources)
        {
            foreach (var field in data.CalculatedFields)
            {
                var error = CheckGraph($"Fields.{data.Name}.{field.Name}", field.Expression, ReportEvaluationPhase.Instance, data.Name,
                    _report.Groups.Count, token, verified);
                if (error is not null) yield return error;
            }
        }
    }

    private static string? FindBoundAncestor(Reporting.Common.EquatableDictionary<string, string> bindings, string path)
    {
        for (int dot = path.LastIndexOf('.'); dot > 0; dot = path.LastIndexOf('.', dot - 1))
        {
            var parent = path[..dot];
            if (bindings.ContainsKey(parent)) return parent;
        }
        return null;
    }

    /// <summary>Returns the earliest phase that consumes the contents of a text box.</summary>
    public static ReportEvaluationPhase TextPhase(TextBoxElement box)
        => box.CanGrow || box.CanShrink || box.PropertyExpressions.ContainsKey(nameof(box.CanGrow))
            || box.PropertyExpressions.ContainsKey(nameof(box.CanShrink)) ? ReportEvaluationPhase.Layout : ReportEvaluationPhase.Drawing;

    private static IEnumerable<string> TextValues(TextBoxElement box)
    {
        if (box.Paragraphs.Count == 0 && box.TextRuns.Count == 0) return [box.Expression];
        var runs = box.Paragraphs.Count > 0 ? box.Paragraphs.SelectMany(p => p.Runs) : box.TextRuns.AsEnumerable();
        return runs.Where(run => run.Kind != TextRunKind.Literal).Select(run => run.Value);
    }

    private IReadOnlyList<string> TextFormulas(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        if (ReportFunctionCall.WithTypedArguments(text) is { } call) return [call];
        if (TemplateRenderer.HasPlaceholders(text))
        {
            var formulas = new List<string>();
            TemplateRenderer.VisitExpressions(text, (start, length) => formulas.Add(text.Substring(start, length)));
            return formulas;
        }
        try { _compiler.Compile(text); }
        catch (ExpressionParseException) { return []; } // The renderer displays a plain string literally.
        return [text];
    }

    /// <summary>Checks only the expressions in rendered text, preserving literal and formatted segments.</summary>
    public LayoutExpressionDiagnostic? ValidateText(string property, string text, ReportEvaluationPhase phase,
        string? source = null, CancellationToken token = default)
    {
        try
        {
            foreach (var formula in TextFormulas(text))
            {
                if (Validate(property, formula, phase, source, token) is { } error) return error;
            }
            return null;
        }
        catch (Exception error) when (error is TemplateSyntaxException or ArgumentException)
        {
            return new(property, phase, "InvalidExpression", [property]);
        }
    }

    /// <summary>Checks an individual property or editor draft using the same dependency rules as preparation.</summary>
    public LayoutExpressionDiagnostic? Validate(string property, string expression, ReportEvaluationPhase phase,
        string? source = null, CancellationToken token = default)
        => CheckGraph(property, expression, phase, source, PropertyOwner(property)?.GroupCount ?? _report.Groups.Count, token);

    private LayoutExpressionDiagnostic? CheckGraph(string property, string expression, ReportEvaluationPhase phase,
        string? source, int groupCount, CancellationToken token, HashSet<(LayoutExpressionDependency Node, int GroupCount)>? verified = null)
    {
        var pending = new Stack<(LayoutExpressionDependency Node, bool Leaving)>();
        var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        verified ??= [];
        var path = new List<string>();
        LayoutExpressionDiagnostic? forwardReference = null;
        pending.Push((new(property, expression, source, phase), false));
        while (pending.TryPop(out var frame))
        {
            token.ThrowIfCancellationRequested();
            var node = frame.Node;
            int scope = node.Phase == ReportEvaluationPhase.ReportData ? 0 : groupCount;
            if (frame.Leaving)
            {
                active.Remove(node.Name);
                path.RemoveAt(path.Count - 1);
                if (forwardReference is null) verified.Add((node, scope));
                continue;
            }
            if (!node.Available) return new(property, node.Phase, "UnavailableReference", [.. path, node.Name]);
            if (node.DeclaredLater) forwardReference ??= new(property, node.Phase, "UnavailableReference", [.. path, node.Name]);
            if (node.Formula is null) continue;
            if (!active.Add(node.Name)) return new(property, node.Phase, "Cycle", [.. path, node.Name]);
            if (verified.Contains((node, scope)))
            {
                active.Remove(node.Name);
                continue;
            }
            path.Add(node.Name);
            pending.Push((node, true));
            try
            {
                foreach (var child in Dependencies(node, scope).Reverse())
                {
                    pending.Push((child, false));
                }
            }
            catch (Exception error) when (error is ExpressionParseException or TemplateSyntaxException or ArgumentException)
            {
                return new(property, node.Phase, "InvalidExpression", path.ToArray());
            }
        }
        return forwardReference;
    }

    private IEnumerable<LayoutExpressionDependency> Dependencies(LayoutExpressionDependency node, int groupCount)
    {
        var parsed = _compiler.Compile(node.Formula!);
        bool beforeRows = node.Phase is ReportEvaluationPhase.Preparation or ReportEvaluationPhase.PageSetup;
        foreach (string function in parsed.GetFunctionNames())
        {
            if ((IsPageFunction(function) && !PageValueAvailable(node.Phase, function))
                || (beforeRows && ExpressionEvaluator.RequiresRows(function))
                || (node.Phase == ReportEvaluationPhase.ReportData && function.ToUpperInvariant() is "ROWNUMBER" or "PREVIOUS" or "RUNNINGVALUE" or "RUNNINGTOTAL"))
            {
                yield return new(function + "()", null, node.Source, node.Phase, false);
            }
        }
        if (node.Phase != ReportEvaluationPhase.Drawing && LayoutAggregateScope.RequiresPlacement(parsed.LogicalExpression!, ParameterScope))
            yield return new("Page or dynamic aggregate scope", null, node.Source, node.Phase, false);

        foreach (var reference in parsed.GetParameterNames())
        {
            if (reference is "Fields.Value" or "Value" && PropertyOwner(node.Name)?.IsMeasure == true &&
                (node.Name.Contains(".ConditionalFormats[", StringComparison.Ordinal) || node.Name.Contains(".Style.", StringComparison.Ordinal)))
            {
                continue;
            }
            var data = FindSource(node.Source);
            var name = reference;
            if (!ExpressionRewriter.TrySplitScope(reference, out var scope, out var member))
            {
                if (IsPageFunction(name))
                {
                    if (!PageValueAvailable(node.Phase, name)) yield return new(name, null, node.Source, node.Phase, false);
                    continue;
                }
                if (name == "GroupKey" && (beforeRows || node.Phase == ReportEvaluationPhase.ReportData))
                    yield return new(name, null, node.Source, node.Phase, false);
                // Bare names resolve in the same order as the evaluator: field, variable, parameter.
                if (data is not null && HasField(data, name)) scope = "Fields";
                else if (FindVariable(name, groupCount) is not null) scope = "Variables";
                else if (FindParameter(name) is not null) scope = "Parameters";
                else continue;
                member = name;
            }
            var parts = member.Split('.', 2);
            name = parts[0];
            switch (scope)
            {
                case "Page":
                    if (!PageValueAvailable(node.Phase, member) || member is not ("Number" or "Total" or "PageNumber" or "TotalPages"))
                        yield return new(reference, null, node.Source, node.Phase, false);
                    break;
                case "ReportItems":
                    if (node.Phase != ReportEvaluationPhase.Drawing || !_namedText.TryGetValue(name, out var producer))
                    {
                        yield return new(reference, null, node.Source, node.Phase, false);
                        break;
                    }
                    var consumer = node.Name.StartsWith("ReportItems.", StringComparison.OrdinalIgnoreCase)
                        ? _namedText.GetValueOrDefault(node.Name[12..])
                        : PropertyOwner(node.Name);
                    // A band's fill is resolved after its contents. An element's appearance is
                    // resolved before its own text and before subsequent elements are emitted.
                    bool later = consumer is not null && consumer.Name != producer.Band
                        && Array.IndexOf(_targets, consumer) <= Array.IndexOf(_targets, producer);
                    yield return new("ReportItems." + name, null, producer.Source, node.Phase, DeclaredLater: later);
                    if (producer.Owner is TextBoxElement output)
                    {
                        foreach (var formula in TextValues(output).SelectMany(TextFormulas))
                        {
                            yield return new("ReportItems." + name, formula, producer.Source, TextPhase(output));
                        }
                    }
                    break;
                case "Parameters":
                    var parameter = FindParameter(name);
                    bool parameterIsLater = node.Name.StartsWith("Parameters.", StringComparison.Ordinal)
                        && IndexOfParameter(node.Name[11..]) < IndexOfParameter(name);
                    yield return new("Parameters." + name, parameter is null ? null : ParameterFormula(parameter),
                        null, parameter is null ? node.Phase : ReportEvaluationPhase.Preparation, parameter is not null, parameterIsLater);
                    break;
                case "Variables":
                    var variable = FindVariable(name, groupCount);
                    bool available = variable is not null && !beforeRows
                        && (node.Phase != ReportEvaluationPhase.ReportData || variable.Scope == VariableScope.Report);
                    var phase = variable?.Scope == VariableScope.Report ? ReportEvaluationPhase.ReportData : node.Phase;
                    yield return new("Variables." + name, string.IsNullOrWhiteSpace(variable?.Expression) ? null : variable.Expression,
                        node.Source, phase, available);
                    break;
                case "Fields":
                    if (parts.Length == 2 && FindSource(name) is { } qualified)
                    {
                        data = qualified;
                        name = parts[1].Split('.')[0];
                    }
                    // A relation can make parent fields available alongside the current row.
                    if (parts.Length == 1 && data is not null && !HasField(data, name))
                        data = _report.DataSources.FirstOrDefault(other => HasField(other, name)) ?? data;
                    var calculated = data?.CalculatedFields.FirstOrDefault(field => Same(field.Name, name));
                    var fieldPath = data is null ? reference : $"Fields.{data.Name}.{name}";
                    bool needsRow = node.Phase == ReportEvaluationPhase.ReportData &&
                        LayoutAggregateScope.ReadsOutsideAggregate(parsed.LogicalExpression!, reference);
                    var fieldPhase = node.Phase == ReportEvaluationPhase.ReportData && !needsRow ? ReportEvaluationPhase.Layout : node.Phase;
                    var calculatedNames = data?.CalculatedFields.Select(field => $"Fields.{data.Name}.{field.Name}").ToList();
                    int current = calculatedNames?.FindIndex(field => Same(field, node.Name)) ?? -1;
                    bool fieldIsLater = current >= 0 && calculatedNames!.FindIndex(field => Same(field, fieldPath)) > current;
                    yield return new(fieldPath, calculated?.Expression, data?.Name, fieldPhase,
                        !beforeRows && !needsRow && (data is null || data.Fields.Count == 0 || HasField(data, name)), fieldIsLater);
                    break;
            }
        }
    }

    private string? ParameterFormula(ReportParameter parameter)
        => !_parameters.ContainsKey(parameter.Name) && parameter.DefaultValue is null
            && !string.IsNullOrWhiteSpace(parameter.DefaultValueExpression) ? parameter.DefaultValueExpression : null;

    private string? ParameterScope(string name)
        => _parameters.TryGetValue(name, out var supplied) ? supplied as string : FindParameter(name)?.DefaultValue as string;

    private ReportParameter? FindParameter(string name) => _report.Parameters.FirstOrDefault(p => Same(p.Name, name));
    private int IndexOfParameter(string name) => _report.Parameters.TakeWhile(p => !Same(p.Name, name)).Count();
    private ReportVariable? FindVariable(string name, int groupCount) => _report.Groups.Take(groupCount).Reverse().SelectMany(g => g.Variables)
        .Concat(_report.Variables).FirstOrDefault(v => Same(v.Name, name));

    private LayoutExpressionTarget? PropertyOwner(string path)
    {
        for (int dot = path.LastIndexOf('.'); dot > 0; dot = path.LastIndexOf('.', dot - 1))
        {
            if (_owners.TryGetValue(path[..dot], out var owner)) return owner;
        }
        return null;
    }
    private DataSourceDefinition? FindSource(string? name) => _report.DataSources.FirstOrDefault(s => Same(s.Name, name));
    private static bool HasField(DataSourceDefinition source, string name)
        => source.Fields.Any(f => Same(f.Name, name)) || source.CalculatedFields.Any(f => Same(f.Name, name));
    private static bool IsPageFunction(string name) => Same(name, "PageNumber") || Same(name, "TotalPages");
    private static bool PageValueAvailable(ReportEvaluationPhase phase, string member)
        => phase == ReportEvaluationPhase.Drawing || (phase == ReportEvaluationPhase.Instance
            && (Same(member, "Total") || Same(member, "TotalPages")));
    private static bool Same(string? left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
