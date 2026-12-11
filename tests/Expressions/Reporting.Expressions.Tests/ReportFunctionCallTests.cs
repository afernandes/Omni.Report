using System.Globalization;
using Xunit;

namespace Reporting.Expressions.Tests;

public sealed class ReportFunctionCallTests
{
    [Theory]
    [InlineData("Code.DeliveryLabel({Fields.UnitPrice})")]
    [InlineData("{Code.DeliveryLabel({Fields.UnitPrice})}")]
    [InlineData("Code.DeliveryLabel(Fields.UnitPrice)")]
    public void Evaluate_UnformattedPriceArgument_PassesDecimalToFunction(string text)
    {
        var evaluator = new ExpressionEvaluator
        {
            CodeFunctionResolver = (name, args) =>
            {
                Assert.Equal("DeliveryLabel", name);
                return Assert.IsType<decimal>(Assert.Single(args)) > 0 ? "Ready" : "Backorder";
            }
        };
        var context = new ReportExpressionContext(evaluator, CultureInfo.GetCultureInfo("pt-BR"));
        var renderer = new TemplateRenderer(evaluator);
        foreach (var price in new[] { 2.50m, 0m })
        {
            context.SetCurrentRow(new Dictionary<string, object?> { ["UnitPrice"] = price });
            Assert.Equal(price > 0 ? "Ready" : "Backorder", renderer.Render(text, context));
        }
    }

    [Theory]
    [InlineData("pt-BR", "C")]
    [InlineData("en-US", "C")]
    [InlineData("pt-BR", @"0.00 'unit' \#")]
    public void Evaluate_FormattedPriceArgument_PassesSameTextAsTemplate(string cultureName, string format)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var evaluator = new ExpressionEvaluator
        {
            CodeFunctionResolver = (_, args) => "Received " + Assert.IsType<string>(Assert.Single(args))
        };
        var context = new ReportExpressionContext(evaluator, culture);
        var renderer = new TemplateRenderer(evaluator);
        var field = "{Fields.UnitPrice:" + format + "}";
        foreach (var price in new[] { 2.50m, 0m })
        {
            context.SetCurrentRow(new Dictionary<string, object?> { ["UnitPrice"] = price });
            var expected = "Received " + renderer.Render(field, context);
            Assert.Equal(expected, evaluator.Evaluate($"Code.DeliveryLabel({field})", context));
            Assert.Equal(expected, renderer.Render("{Code.DeliveryLabel(" + field + ")}", context));
        }
    }

    [Fact]
    public void Render_NestedCallAndQuotedBraces_PreservesGroupingLiteralsAndResultFormat()
    {
        var evaluator = new ExpressionEvaluator
        {
            CodeFunctionResolver = (name, args) =>
            {
                Assert.Equal("Amount", name);
                Assert.Equal("literal {id})", args[1]);
                return args[0];
            }
        };
        var context = new ReportExpressionContext(evaluator, CultureInfo.InvariantCulture);
        context.SetCurrentRow(new Dictionary<string, object?> { ["Price"] = 2.5m });
        var renderer = new TemplateRenderer(evaluator);
        Assert.Equal("Total 7.00", renderer.Render("Total {Code.Amount(2 * {Fields.Price + 1}, 'literal {id})'):F2}", context));
        Assert.Equal("Code.Amount(2.50) (unit)", renderer.Render("Code.Amount({Fields.Price:F2}) (unit)", context));
    }
}
