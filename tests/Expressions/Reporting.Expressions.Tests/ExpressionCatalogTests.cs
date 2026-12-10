using System.Globalization;
using Xunit;

namespace Reporting.Expressions.Tests;

public sealed class ExpressionCatalogTests
{
    public static IEnumerable<object[]> Examples => ExpressionFunctionCatalog.BuiltIns.Select(f => new object[] { f.Example });

    [Theory]
    [MemberData(nameof(Examples))]
    public void Evaluate_AdvertisedExample_ReturnsAValue(string expression)
    {
        var evaluator = new ExpressionEvaluator();
        var context = new ReportExpressionContext(evaluator, CultureInfo.InvariantCulture);
        context.SetCurrentRow(new Dictionary<string, object?> { ["Total"] = 12.5m });
        Assert.NotNull(evaluator.Evaluate(expression, context));
    }

    [Fact]
    public void CreateResolver_RegisteredAndLegacyFunctions_DispatchesWithoutAmbiguity()
    {
        var functions = new ExpressionFunctionRegistry()
            .Register("NetAmount", (decimal gross, decimal discount) => gross - discount, "Sales", "Amount after discount.");
        var resolve = functions.CreateResolver((name, _) => name == "Legacy" ? 42 : -1);
        Assert.Equal(9m, resolve("NetAmount", [12, 3]));
        Assert.Equal(42, resolve("Legacy", []));
        Assert.Throws<ArgumentException>(() => resolve("NetAmount", [12]));
        Assert.Throws<ArgumentException>(() => resolve("NetAmount", [12, null]));
        Assert.Throws<ArgumentException>(() => resolve("NetAmount", ["bad", 1]));
        Assert.Throws<ArgumentException>(() => functions.Register("NetAmount", () => 1));
        Assert.Contains("gross: Decimal", Assert.Single(functions.Functions).Signature);
    }

    [Fact]
    public void Validate_NestedApplicationFunction_ChecksArityWithoutInvokingDelegate()
    {
        var functions = new ExpressionFunctionRegistry().Register("Fail", (int value) =>
            value == 1 ? throw new InvalidOperationException() : value);
        var compiler = new ExpressionCompiler();
        Assert.Null(functions.Validate(compiler.Compile("Abs(Code.Fail(1))").LogicalExpression!));
        Assert.NotNull(functions.Validate(compiler.Compile("Abs(Code.Fail())").LogicalExpression!));
    }

    [Fact]
    public void Render_EscapedBracesQuotedColonAndTernary_UsesSameTokensAsValidation()
    {
        const string text = "{{title}} {Concat('a:b', '}')} {true ? 2 : 3:N2}";
        var tokens = new List<string>();
        TemplateRenderer.VisitExpressions(text, (start, length) => tokens.Add(text.Substring(start, length)));
        Assert.Equal(["Concat('a:b', '}')", "true ? 2 : 3"], tokens);
        Assert.Equal("{title} a:b} 2.00", new TemplateRenderer().Render(text,
            new ReportExpressionContext(culture: CultureInfo.InvariantCulture)));
    }
}
