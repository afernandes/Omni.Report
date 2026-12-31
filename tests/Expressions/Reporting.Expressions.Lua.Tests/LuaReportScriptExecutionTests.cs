using Reporting.Common;
using Reporting.Expressions.Scripting;
using Xunit;

namespace Reporting.Expressions.Lua.Tests;

public sealed class LuaReportScriptExecutionTests
{
    private const string Source = """
        local count = 0
        function DeliveryLabel(qtd)
            count = count + 1
            if count ~= 1 then return "Repeated" end
            return qtd > 0 and "Ready" or "Backorder"
        end
        """;

    private static LuaReportScriptExecution Host(Func<ReportDefinition, bool> authorize, int maxWorkers = 1)
        => new(Path.Combine(AppContext.BaseDirectory, "Reporting.Expressions.Lua.Worker.dll"), authorize, maxWorkers);

    private static ReportDefinition Report(string source) => ReportDefinition.Empty("Shipping") with
    {
        Scripts = EquatableArray.Create(new ReportScript("Main", "lua", source))
    };

    [Fact]
    public void Invoke_TranslatedMessage_UsesFreshGlobalsAndOnlyDeclaredMessages()
    {
        var definition = Report("""
            function Describe(value)
                local text = Report.Language .. "/" .. Report.Culture .. "/" .. Tr("item", value)
                Report.Language = "modified"
                return text .. "/" .. Tr("private")
            end
            """) with
        {
            Messages = new(new Dictionary<string, string> { ["item"] = "Item {0}" })
        };
        var messages = new Globalization.ReportLanguage("fr", "en-US")
        {
            Lookup = (key, _) => key == "item" ? "Article {0}" : "Hidden"
        }.Bind([], messages: definition.Messages);
        using var run = Host(_ => true).Open(definition, default);
        Assert.Equal("fr/en-US/Article 4/private", run.Invoke("Describe", [4], messages));
        Assert.Equal("fr/en-US/Article 7/private", run.Invoke("Describe", [7], messages));
    }

    [Fact]
    public void Invoke_AuthorizedModule_UsesFreshLocalsAndHostPrecedence()
    {
        using var run = Host(_ => true).Open(Report(Source), default);
        Assert.Equal("Ready", run.Invoke("DeliveryLabel", [4]));
        Assert.Equal("Backorder", run.Invoke("DeliveryLabel", [0m]));
        var resolver = new ExpressionFunctionRegistry()
            .Register("DeliveryLabel", (int quantity) => "Host").CreateResolver(run.Invoke);
        Assert.Equal("Host", resolver("DeliveryLabel", [4]));
    }

    [Fact]
    public void Evaluate_PriceWithAndWithoutFormat_LuaReturnsTheOriginalArgumentTypes()
    {
        using var run = Host(_ => true).Open(Report("function DeliveryLabel(price) return price end"), default);
        var evaluator = new ExpressionEvaluator { CodeFunctionResolver = run.Invoke };
        var culture = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
        var context = new ReportExpressionContext(evaluator, culture);
        context.SetCurrentRow(new Dictionary<string, object?> { ["UnitPrice"] = 2.50m });

        var number = evaluator.Evaluate("Code.DeliveryLabel({Fields.UnitPrice})", context);
        var currency = evaluator.Evaluate("Code.DeliveryLabel({Fields.UnitPrice:C})", context);

        Assert.Equal(2.5d, Assert.IsType<double>(number));
        Assert.Equal(2.50m.ToString("C", culture), Assert.IsType<string>(currency));
    }

    [Fact]
    public void Open_EditedScript_RequiresANewAuthorizationDecision()
    {
        var approved = Report(Source);
        var host = Host(candidate => candidate == approved);
        using var denied = host.Open(Report(Source.Replace("Ready", "Changed")), default);
        Assert.Contains("disabled", Assert.Throws<ReportScriptExecutionException>(() => denied.Invoke("DeliveryLabel", [4])).Message);
        using var allowed = host.Open(approved, default);
        Assert.Equal("Ready", allowed.Invoke("DeliveryLabel", [4]));
    }

    [Fact]
    public void Invoke_LimitedWorker_TimesOutAndReturnsCapacity()
    {
        var host = Host(_ => true);
        using var run = host.Open(Report("function NeverFinishes() while true do end end"), default);
        Assert.Contains("time limit", Assert.Throws<ReportScriptExecutionException>(() => run.Invoke("NeverFinishes", [])).Message);
        using var next = host.Open(Report(Source), default);
        Assert.Equal("Ready", next.Invoke("DeliveryLabel", [4]));
    }

    [Fact]
    public void Invoke_ConcurrentRuns_EnforcesHostCapacityAndCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        var host = Host(_ => true);
        using var active = host.Open(Report(Source), cancellation.Token);
        Assert.Equal("Ready", active.Invoke("DeliveryLabel", [4]));
        using var waiting = host.Open(Report(Source), default);
        Assert.Contains("busy", Assert.Throws<ReportScriptExecutionException>(() => waiting.Invoke("DeliveryLabel", [0])).Message);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => active.Invoke("DeliveryLabel", [0]));
    }

    [Fact]
    public void Invoke_MultipleModules_ResolvesHelpersAndExcludesHostCapabilities()
    {
        var definition = Report(Source) with
        {
            Scripts = EquatableArray.Create(new ReportScript("Main", "lua", Source),
                new ReportScript("Other", "lua", """
                    function Label(qty) return DeliveryLabel(qty) end
                    function Restricted()
                        return io == nil and os == nil and debug == nil and require == nil and load == nil and clr == nil
                    end
                    """))
        };
        using var run = Host(_ => true).Open(definition, default);
        Assert.Equal("Backorder", run.Invoke("Label", [0]));
        Assert.Equal(true, run.Invoke("Restricted", []));
    }
}
