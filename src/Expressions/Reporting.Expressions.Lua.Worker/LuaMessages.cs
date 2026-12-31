using System.Globalization;
using System.Text.Json;
using MoonSharp.Interpreter;
using Reporting.Globalization;

namespace Reporting.Expressions.Lua.Worker;

internal sealed class LuaMessages
{
    private readonly Dictionary<string, MessagePattern> _patterns;
    private readonly string _language;
    private readonly CultureInfo _culture;

    internal LuaMessages(JsonElement setup)
    {
        _patterns = setup.GetProperty("patterns").Deserialize<Dictionary<string, string>>()!
            .ToDictionary(pair => pair.Key, pair => new MessagePattern(pair.Value), StringComparer.Ordinal);
        _language = setup.GetProperty("language").GetString()!;
        _culture = new CultureInfo(setup.GetProperty("culture").GetString()!, false);
        _culture.NumberFormat.CurrencySymbol = setup.GetProperty("currency").GetString()!;
    }

    internal void Install(Script script, Table environment)
    {
        var report = new Table(script);
        report.Set("Language", DynValue.NewString(_language));
        report.Set("Culture", DynValue.NewString(_culture.Name));
        environment.Set("Report", DynValue.NewTable(report));
        environment.Set("Tr", DynValue.NewCallback(Translate));
    }

    private DynValue Translate(ScriptExecutionContext context, CallbackArguments arguments)
    {
        if (arguments.Count is < 1 or > 65 || arguments[0].Type != DataType.String ||
            string.IsNullOrWhiteSpace(arguments[0].String) || arguments[0].String.Length > 16384)
        {
            throw new ScriptRuntimeException("Tr expects a message key and up to 64 scalar arguments.");
        }
        var key = arguments[0].String;
        var values = new object?[arguments.Count - 1];
        for (int i = 1; i < arguments.Count; i++)
        {
            var argument = arguments[i];
            values[i - 1] = argument.Type switch
            {
                DataType.String when argument.String.Length <= 16384 => argument.String,
                DataType.Number when double.IsFinite(argument.Number) => argument.Number,
                DataType.Boolean => argument.Boolean,
                DataType.Nil => null,
                _ => throw new ScriptRuntimeException("Tr accepts bounded scalar arguments only.")
            };
        }
        var pattern = _patterns.TryGetValue(key, out var declared) ? declared : new MessagePattern(key);
        return DynValue.NewString(pattern.Render(_culture, values));
    }
}
