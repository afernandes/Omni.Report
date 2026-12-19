using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Layout.Primitives;

namespace Reporting.Layout.Internal;

/// <summary>Evaluates a scalar once, retaining its display format independently of its value.</summary>
internal readonly record struct ResolvedText(string Text, object? Value = null, string? Format = null)
{
    public static ResolvedText From(ReportElement? content, ExpressionEvaluator evaluator,
        TemplateRenderer templates, IReportExpressionContext context, string? format)
    {
        if (content is not TextBoxElement box) return new((content as LabelElement)?.Text ?? string.Empty);
        var expression = box.Expression;
        if (TemplateRenderer.TryGetSingleValue(expression, out var single, out var inlineFormat))
        {
            format = inlineFormat ?? format;
            var scalar = evaluator.Evaluate(single, context);
            return new(ValueFormatter.Format(scalar, format, context.Culture), scalar, format);
        }
        if (TemplateRenderer.HasPlaceholders(expression)) return new(templates.Render(expression, context));
        try
        {
            var value = evaluator.Evaluate(expression, context);
            return new(ValueFormatter.Format(value, format, context.Culture), value, format);
        }
        catch (ExpressionParseException)
        {
            return new(expression, expression);
        }
    }

    public DrawTextPrimitive ApplyTo(DrawTextPrimitive target, IReportExpressionContext context) =>
        target with
        {
            SemanticValue = Value is string or char or bool or byte or sbyte or short or ushort or int
                or uint or long or ulong or float or double or decimal or DateTime or DateTimeOffset or Guid ? Value : null,
            ValueFormat = Format,
            ValueCultureName = Format is null ? null : context.Culture.Name
        };
}
