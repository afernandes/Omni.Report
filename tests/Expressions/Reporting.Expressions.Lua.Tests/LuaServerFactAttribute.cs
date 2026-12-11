using Xunit;

namespace Reporting.Expressions.Lua.Tests;

internal sealed class LuaServerFactAttribute : FactAttribute
{
    public LuaServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OMNIREPORT_TEST_LUALS")))
        {
            Skip = "Set OMNIREPORT_TEST_LUALS to run against a host-installed Lua language server.";
        }
    }
}
