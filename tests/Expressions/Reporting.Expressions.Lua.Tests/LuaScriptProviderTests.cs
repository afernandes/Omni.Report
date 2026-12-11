using Reporting.Expressions.Lua;
using Reporting.Expressions.Scripting;
using Xunit;

namespace Reporting.Expressions.Lua.Tests;

public sealed class LuaScriptProviderTests
{
    [Fact]
    public void Validate_TopLevelErrorCall_CompilesWithoutExecution()
    {
        var provider = new LuaScriptProvider();
        Assert.Null(provider.Validate("error('must not execute')"));
        Assert.Null(provider.Validate(provider.NewBlockSource));
    }

    [Fact]
    public void Validate_InvalidSyntax_ReturnsSourcePosition()
    {
        var diagnostic = new LuaScriptProvider().Validate("-- first line\nlocal = 1");
        Assert.NotNull(diagnostic);
        Assert.Equal(2, diagnostic.Line);
        Assert.True(diagnostic.Column > 0);
    }

    [Fact]
    public async Task OpenEditorAsync_NoServer_FailsWithoutAffectingValidation()
    {
        var provider = new LuaScriptProvider();
        Assert.False(provider.HasLanguageService);
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.OpenEditorAsync(["return 1"], default));
        Assert.Null(provider.Validate("return 1"));
    }

    [Fact]
    public async Task DescribeFunctionsAsync_WithoutLuaLs_FindsOnlyTopLevelGlobalDeclarations()
    {
        const string source = """
            --[=[ function Commented() end ]=]
            local text = "function Quoted() end"
            local function Private() end
            function DeliveryLabel(
                qtd)
                local function Nested() end
                return qtd > 0 and "Ready" or "Backorder"
            end
            local Hidden
            function Hidden() end
            function inventory:Method() end
            if false then function Conditional() end end
            """;
        var functions = await new LuaScriptProvider().DescribeFunctionsAsync(["", source], default);
        var function = Assert.Single(functions);
        Assert.Equal("Code.DeliveryLabel(qtd)", function.Signature);
        Assert.Equal(new ScriptFunctionLocation(1, 4, 10), function.Declaration);
    }

    [LuaServerFact]
    public async Task OpenEditorAsync_TwoBlocks_ResolvesSymbolsAndUpdatesDiagnostics()
    {
        var provider = new LuaScriptProvider(Environment.GetEnvironmentVariable("OMNIREPORT_TEST_LUALS"), 1);
        string[] sources = [provider.NewBlockSource, "return DeliveryLabel(1)"];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var ct = timeout.Token;
        await using (var session = await provider.OpenEditorAsync(sources, ct))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => provider.OpenEditorAsync(sources, ct));
            var hover = await session.QueryAsync(ScriptEditorQuery.Hover, 1, 0, 12, ct);
            Assert.Contains("quantity", hover.ToString());
            var definition = await session.QueryAsync(ScriptEditorQuery.Definition, 1, 0, 12, ct);
            Assert.Equal(0, definition!.Value[0].GetProperty("document").GetInt32());
            Assert.Equal(2, definition.Value[0].GetProperty("range").GetProperty("start").GetProperty("line").GetInt32());

            await session.UpdateAsync(1, "return Deliv", ct);
            var completion = await session.QueryAsync(ScriptEditorQuery.Completion, 1, 0, 12, ct);
            Assert.Contains("DeliveryLabel", completion.ToString());

            await session.UpdateAsync(1, "local = 1", ct);
            while (true)
            {
                var diagnostics = await session.QueryAsync(ScriptEditorQuery.Diagnostics, 1, 0, 0, ct);
                if (diagnostics is { } entries && entries.GetArrayLength() > 0) break;
                await Task.Delay(100, ct);
            }
        }
        var functions = await provider.DescribeFunctionsAsync([sources[0] + "\nlocal function Hidden() end"], ct);
        var function = Assert.Single(functions);
        Assert.Equal("Code.DeliveryLabel(quantity)", function.Signature);
    }
}
