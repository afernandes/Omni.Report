using System.Globalization;
using Reporting.Metadata;
using Reporting.Geometry;

namespace Reporting.Expressions;

/// <summary>A flow detail's nominal height, resolved before the paginator measures its contents.</summary>
public sealed class DetailHeightExpression
{
    private readonly string _expression;

    private DetailHeightExpression(string expression) => _expression = expression;

    /// <summary>Checks the binding and its declared dependencies once before iterating the detail rows.</summary>
    public static DetailHeightExpression Prepare(string expression, ExpressionCompiler compiler,
        ReportDefinition definition, IReadOnlyDictionary<string, object?> parameters)
    {
        var validator = new LayoutExpressionValidator(definition, parameters, compiler);
        var diagnostic = validator.Validate("Detail.Height", expression, ReportEvaluationPhase.Layout, definition.Detail.DataSetName);
        if (diagnostic is not null) throw new LayoutExpressionValidationException(diagnostic);
        return new DetailHeightExpression(expression);
    }

    /// <summary>Resolves a nonnegative length. Numeric results are expressed in millimeters.</summary>
    public Unit Evaluate(ExpressionEvaluator evaluator, IReportExpressionContext context)
        => Evaluate(_expression, evaluator, context);

    /// <summary>Evaluates a height expression after validating the containing report.</summary>
    public static Unit Evaluate(string expression, ExpressionEvaluator evaluator, IReportExpressionContext context)
    {
        object? result;
        try
        {
            result = evaluator.Evaluate(expression, context);
        }
        catch (Exception ex) when (ex is ExpressionParseException or ExpressionEvaluationException)
        {
            throw new InvalidOperationException($"Detail.Height could not evaluate '{expression}': {ex.Message}", ex);
        }
        if (result is Unit { Mils: >= 0 } length) return length;
        if (result is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal)
        {
            double millimeters = Convert.ToDouble(result, CultureInfo.InvariantCulture);
            if (millimeters >= 0 && millimeters <= new Unit(int.MaxValue).ToMm()) return Unit.FromMm(millimeters);
        }
        throw new InvalidOperationException($"Detail.Height requires a finite, nonnegative length in millimeters. Expression '{expression}' returned '{result ?? "null"}'.");
    }
}
