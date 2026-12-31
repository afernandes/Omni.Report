using Reporting.Expressions.Lua;
using Reporting.Globalization;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Serialization;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class TranslationFunctionTests
{
    [Fact]
    public async Task PaginateAsync_ConcurrentLocalizedOrders_SharesPatternsWithoutLeakingContext()
    {
        var report = Sample41_LocalizedOrders.Build();
        var host = new LuaReportScriptExecution(Path.Combine(AppContext.BaseDirectory,
            "Reporting.Expressions.Lua.Worker.dll"), definition => definition == report.Definition);
        var original = report.WithScripts(host);
        var results = await Task.WhenAll(
            Task.Run(() => original.PaginateAsync()),
            Task.Run(() => original.WithLanguage(new ReportLanguage("pt-BR")).PaginateAsync()),
            Task.Run(() => original.WithLanguage(new ReportLanguage("es-MX", "en-US")).PaginateAsync()));
        string[] expected = ["Order B200 · R$ 1.234,75", "Pedido B200 · R$ 1.234,75", "R$1,234.75 · Pedido B200"];
        for (int i = 0; i < results.Length; i++)
        {
            var items = Assert.Single(results[i].Pages).Primitives.OfType<DrawTextPrimitive>();
            foreach (var id in new[] { "direct", "lua", "host" })
                Assert.Equal(expected[i], items.Last(item => item.SourceElementId == id).Text.Replace('\u00a0', ' '));
        }
    }

    [Fact]
    public void Tr_ReopenedDocumentAndCanvas_UsesTheSameTypedValuesAndRejectsAlteredPatterns()
    {
        var source = Sample41_LocalizedOrders.Build().Definition;
        var serializer = new OmniPackageSerializer();
        var restored = serializer.LoadFromBytes(serializer.SaveToBytes(source));
        Assert.Equal(source.Messages, restored.Messages);
        var issues = new List<TranslationIssue>();
        var language = new ReportLanguage("es-MX", "en-US")
        {
            Lookup = (_, culture) => culture.Name == "es-MX" ? "{0} {1:N2}" : null,
            Diagnostic = (_, _, issue) => issues.Add(issue)
        };
        var messages = language.Bind(restored.Translations, restored.ResolveCulture(), restored.Messages);
        Assert.Equal("R$1,234.75 · Pedido A{1}", messages.Tr("order.summary", "A{1}", 1234.75m));
        Assert.Equal([TranslationIssue.Invalid], issues);
        Assert.Throws<FormatException>(() => messages.Tr("order.summary", "A"));
        Assert.Equal("Unknown", messages.Tr("Unknown"));
        Assert.Equal("es-MX", messages.Language);
        Assert.Equal("en-US", messages.Culture.Name);
    }

    [Fact]
    public async Task PaginateAsync_RegisteredContext_HidesInjectedParameterAndExposesExecutionLanguage()
    {
        var report = ReportBuilder.Create("Orders")
            .UseFunctions(functions => functions.Register("Describe", (ReportMessages context, int count) =>
                context.Language + "/" + context.Culture.Name + "/" + count))
            .Detail(band => band.Height(25)
                .Text("Code.Describe(2)").Bounds(0, 0, 120, 7)
                .Text("{ReportLanguage()} / {ReportCulture()}").Bounds(0, 8, 120, 7))
            .Build();
        var function = Assert.Single(report.Functions!.Functions);
        Assert.Equal(1, function.ParameterCount);
        Assert.DoesNotContain("ReportMessages", function.Signature);
        var result = await report.WithLanguage(new ReportLanguage("fr", "de-DE")).PaginateAsync();
        Assert.Equal(["fr/de-DE/2", "fr / de-DE"], result.Pages[0].Primitives.OfType<DrawTextPrimitive>().Select(p => p.Text));
    }
}
