using NCalc.Extensions;
using Reporting.Paper;

namespace Reporting.Expressions;

/// <summary>Validates a report-local policy once and resolves decorations using page values only.</summary>
public sealed class WatermarkResolver
{
    private readonly Dictionary<string, NamedWatermark> _marks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, WatermarkImage> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly WatermarkPolicy _policy;
    private readonly PageForm? _form;
    private readonly PageWatermark? _fallback;
    private readonly string?[] _byDepth;
    private readonly ExpressionCompiler _compiler;
    private readonly ExpressionEvaluator _evaluator;
    private readonly HashSet<string> _parameters;

    /// <summary>Whether resolution must wait for a definitive page count.</summary>
    public bool RequiresTotalPages { get; private set; }

    /// <summary>Checks every binding and reference, including those in lower-priority rules.</summary>
    public WatermarkResolver(ReportDefinition report, ExpressionCompiler? compiler = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        _policy = report.Watermarks ?? new WatermarkPolicy();
        _fallback = report.PageSetup.Watermark;
        _compiler = compiler ?? new ExpressionCompiler();
        _evaluator = new ExpressionEvaluator(_compiler);
        _parameters = report.Parameters.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _form = report.PageSetup.Form;
        if (_form?.Expressions is { } bindings)
        {
            Validate(bindings.Visible, "Form.Visible");
            Validate(bindings.PreserveAspectRatio, "Form.PreserveAspectRatio");
            Validate(bindings.X, "Form.X");
            Validate(bindings.Y, "Form.Y");
            Validate(bindings.Width, "Form.Width");
            Validate(bindings.Height, "Form.Height");
        }
        foreach (var (key, image) in _policy.Images)
        {
            if (string.IsNullOrWhiteSpace(key) || image is null || image.Data.Count == 0 || !_images.TryAdd(key, image))
            {
                throw new InvalidOperationException($"Invalid or duplicate watermark image '{key}'.");
            }
        }
        foreach (var mark in _policy.Marks)
        {
            if (mark?.Appearance is null || string.IsNullOrWhiteSpace(mark.Name) || !_marks.TryAdd(mark.Name, mark))
            {
                throw new InvalidOperationException($"Invalid or duplicate watermark '{mark?.Name}'.");
            }
            Validate(mark.EnabledExpression, mark.Name);
            Validate(mark.TextExpression, mark.Name);
            Validate(mark.ImageKeyExpression, mark.Name);
        }
        CheckName(_policy.DefaultName);
        _byDepth = new string?[report.Groups.Count + 1];
        var groups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (group, name) in _policy.Groups)
        {
            if (string.IsNullOrWhiteSpace(name) || !groups.TryAdd(group, name) ||
                !report.Groups.Any(g => string.Equals(g.Name, group, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Invalid watermark mapping for group '{group}'.");
            }
            CheckName(name);
        }
        for (int i = 0; i < report.Groups.Count; i++)
            _byDepth[i + 1] = groups.GetValueOrDefault(report.Groups[i].Name) ?? _byDepth[i];

        int index = 0;
        foreach (var rule in _policy.Rules)
        {
            if (rule?.Pages is null) throw new InvalidOperationException($"Missing page selector for rule {index}.");
            CheckName(rule.Name);
            Validate(rule.Condition, $"Rules[{index++}]");
        }
    }

    /// <summary>Resolves the first matching rule, then the first visible detail's group, then the default.</summary>
    public PageWatermark? Resolve(IReportExpressionContext context, int groupDepth = 0)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Resolve(context, groupDepth, context.TotalPages > 0 ? context.PageNumber == context.TotalPages : null);
    }

    /// <summary>Uses the physical page boundary to match Last without requiring a counting pass.</summary>
    public PageWatermark? Resolve(IReportExpressionContext context, int groupDepth, bool? isLastPage)
        => Resolve(context, groupDepth, isLastPage, out _, out _);

    /// <summary>Reports the zero-based winning rule and selected name for authoring diagnostics.</summary>
    public PageWatermark? Resolve(IReportExpressionContext context, int groupDepth, bool? isLastPage,
        out int? winningRule, out string? selectedName)
    {
        ArgumentNullException.ThrowIfNull(context);
        if ((uint)groupDepth >= (uint)_byDepth.Length) throw new ArgumentOutOfRangeException(nameof(groupDepth));
        if (context.PageNumber < 1 || (RequiresTotalPages && context.TotalPages < context.PageNumber))
        {
            throw new InvalidOperationException("Watermark resolution requires valid physical page numbers.");
        }
        for (int i = 0; i < _policy.Rules.Count; i++)
        {
            var rule = _policy.Rules[i];
            bool matches = rule.Pages.Equals(WatermarkPages.Last)
                ? isLastPage ?? throw new InvalidOperationException("Last requires a page boundary or page count.")
                : rule.Pages.Matches(context.PageNumber);
            if (matches && (rule.Condition is null || EvaluateFlag(rule.Condition, context)))
            {
                winningRule = i;
                selectedName = rule.Name;
                return rule.Name is null ? null : Bind(_marks[rule.Name], context);
            }
        }
        winningRule = null;
        var name = selectedName = _byDepth[groupDepth] ?? _policy.DefaultName;
        return name is null ? _fallback : Bind(_marks[name], context);
    }

    private PageWatermark? Bind(NamedWatermark mark, IReportExpressionContext context)
    {
        var appearance = mark.Appearance;
        if (!(mark.EnabledExpression is { } condition ? EvaluateFlag(condition, context) : appearance.Enabled))
        {
            return null;
        }
        var text = appearance.Text;
        if (mark.TextExpression is { } formula)
        {
            var value = Convert.ToString(_evaluator.Evaluate(formula, context), context.Culture);
            text = (text ?? new WatermarkText("")) with { Value = value ?? "" };
        }
        var image = appearance.Image;
        if (mark.ImageKeyExpression is { } source)
        {
            var key = _evaluator.Evaluate(source, context) as string;
            if (key is null || !_images.TryGetValue(key, out var resource))
            {
                throw new InvalidOperationException($"Unknown embedded image for watermark '{mark.Name}'.");
            }
            image = image is null ? resource : image with { Data = resource.Data };
        }
        return appearance with { Enabled = true, Text = text, Image = image };
    }

    /// <summary>Returns the physical artwork for the current page.</summary>
    public PageForm? ResolveForm(IReportExpressionContext context) =>
        _form?.Expressions is { } bindings
            ? bindings.Resolve(_form, formula => _evaluator.Evaluate(formula, context))
            : _form;

    private bool EvaluateFlag(string formula, IReportExpressionContext context) =>
        _evaluator.Evaluate(formula, context) is bool result ? result
            : throw new InvalidOperationException($"Watermark condition '{formula}' must return a Boolean.");

    private void CheckName(string? name)
    {
        if (name is not null && !_marks.ContainsKey(name))
        {
            throw new InvalidOperationException($"Unknown watermark '{name}'.");
        }
    }

    private void Validate(string? formula, string owner)
    {
        if (formula is null) return;
        var expression = _compiler.Compile(formula);
        foreach (var reference in expression.GetParameterNames())
        {
            if (reference is "Page.Total" or "Page.TotalPages" or "TotalPages")
            {
                RequiresTotalPages = true;
            }
            else if (reference is not ("Page.Number" or "Page.PageNumber" or "PageNumber") &&
                !(ExpressionRewriter.TrySplitScope(reference, out var scope, out var member)
                    && scope == "Parameters" && _parameters.Contains(member)))
            {
                throw new InvalidOperationException($"'{reference}' is unavailable in watermark '{owner}'.");
            }
        }
        foreach (var function in expression.GetFunctionNames())
        {
            if (function.ToUpperInvariant() is not ("IIF" or "IF" or "CONCAT" or "FORMAT" or "FORMATCURRENCY"
                or "FORMATNUMBER" or "ISNOTHING" or "ISNULL" or "LEN" or "LOWER" or "ROUND" or "TRIM"
                or "UPPER" or "ABS" or "COALESCE"))
            {
                throw new InvalidOperationException($"'{function}' is unavailable in watermark '{owner}'.");
            }
        }
    }
}
