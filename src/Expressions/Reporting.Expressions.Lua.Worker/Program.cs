using System.Text;
using System.Text.Json;
using MoonSharp.Interpreter;

namespace Reporting.Expressions.Lua.Worker;

internal static class Program
{
    private static int Main()
    {
        Console.InputEncoding = new UTF8Encoding(false);
        Console.OutputEncoding = new UTF8Encoding(false);
        // Also bound an orphaned computation if the parent disappears during a call.
        using var lifetime = new Timer(_ => Environment.Exit(2), null, TimeSpan.FromSeconds(35), Timeout.InfiniteTimeSpan);
        try
        {
            using var setup = JsonDocument.Parse(Console.ReadLine() ?? "");
            var modules = setup.RootElement.GetProperty("sources").Deserialize<string[]>()!;
            var messages = new LuaMessages(setup.RootElement);
            var script = new Script(CoreModules.None);
            var environment = new Table(script);
            var chunks = modules.Select((source, index) =>
                script.LoadString(source, environment, $"Module {index + 1}")).ToArray();
            Reply(null);
            while (Console.ReadLine() is { } request)
            {
                using var json = JsonDocument.Parse(request);
                var name = json.RootElement[0].GetString()!;
                var arguments = json.RootElement[1].EnumerateArray().Select(ToLua).ToArray();

                // Reuse bytecode, but give each expression fresh globals and local closures.
                // Look-ahead, repeated pages and record testing may evaluate a row more than once.
                environment.Clear();
                messages.Install(script, environment);
                foreach (var chunk in chunks) script.Call(chunk);
                var function = environment.Get(name);
                if (function.Type != DataType.Function)
                    throw new InvalidOperationException($"Unknown report function 'Code.{name}'.");
                var result = script.Call(function, arguments);
                Reply(result.Type switch
                {
                    DataType.Nil or DataType.Void => null,
                    DataType.Boolean => result.Boolean,
                    DataType.Number when double.IsFinite(result.Number) => result.Number,
                    DataType.String when result.String.Length <= 16384 => result.String,
                    _ => throw new InvalidOperationException("A report function must return a bounded scalar value.")
                });
            }
            return 0;
        }
        catch (Exception ex) when (ex is InterpreterException or InvalidOperationException or JsonException or ArgumentException or FormatException)
        {
            string error = ex is InterpreterException lua ? lua.DecoratedMessage ?? lua.Message : ex.Message;
            Console.WriteLine(JsonSerializer.Serialize(new { error = error[..Math.Min(error.Length, 512)] }));
            return 1;
        }
    }

    private static DynValue ToLua(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => DynValue.NewNumber(value.GetDouble()),
        JsonValueKind.True or JsonValueKind.False => DynValue.NewBoolean(value.GetBoolean()),
        JsonValueKind.String => DynValue.NewString(value.GetString()),
        JsonValueKind.Null => DynValue.Nil,
        _ => throw new InvalidOperationException("Unsupported report function argument.")
    };

    private static void Reply(object? value) => Console.WriteLine(JsonSerializer.Serialize(new { value }));
}
