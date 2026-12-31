using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Reporting.Expressions.Scripting;

namespace Reporting.Expressions.Lua;

internal sealed class LuaReportScriptRun(ReportDefinition definition, bool authorized, string workerPath,
    SemaphoreSlim capacity, CancellationToken cancellationToken) : IReportScriptRun
{
    private readonly object _gate = new();
    private Process? _worker;
    private HashSet<string>? _exports;
    private CancellationTokenSource? _lifetime;
    private CancellationTokenRegistration _onCancellation;
    private bool _disposed;

    private Globalization.ReportMessages? _messages;

    public object? Invoke(string name, object?[] arguments) => InvokeCore(name, arguments, null);

    public object? Invoke(string name, object?[] arguments, Globalization.ReportMessages messages) =>
        InvokeCore(name, arguments, messages);

    private object? InvokeCore(string name, object?[] arguments, Globalization.ReportMessages? messages)
    {
        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!authorized)
                throw new ReportScriptExecutionException("Report script execution is disabled by the host.");
            try
            {
                if (_lifetime?.IsCancellationRequested == true)
                    throw new ReportScriptExecutionException("The Lua execution time limit was reached.");
                if (_worker is null)
                {
                    _messages = messages ?? Globalization.ReportMessages.Original(definition.Translations, definition.ResolveCulture(), definition.Messages);
                    Start(_messages);
                }
                else if (messages is not null && !ReferenceEquals(messages, _messages))
                {
                    throw new ReportScriptExecutionException("A Lua worker cannot switch document contexts.");
                }
                if (!_exports!.Contains(name))
                    throw new ReportScriptExecutionException("Unknown report function.", $"Code.{name}");
                if (arguments.Length > 64)
                    throw new ReportScriptExecutionException("The report function arguments exceed the supported limits.");
                var values = arguments.Select(ToScalar).ToArray();
                var request = JsonSerializer.Serialize(new object[] { name, values });
                if (request.Length > 131072)
                    throw new ReportScriptExecutionException("The report function arguments exceed the supported limits.");
                return Exchange(request, TimeSpan.FromSeconds(2));
            }
            catch
            {
                Dispose();
                cancellationToken.ThrowIfCancellationRequested();
                throw;
            }
        }
    }

    private void Start(Globalization.ReportMessages messages)
    {
        var sources = definition.Scripts.Where(m => m.LanguageId == "lua" && m.Version == 1).Select(m => m.Source).ToArray();
        var exports = LuaFunctionCatalog.Read(sources, cancellationToken, requireValidSource: true);
        _exports = new HashSet<string>(StringComparer.Ordinal);
        foreach (var function in exports)
        {
            if (!_exports.Add(function.Name["Code.".Length..]))
                throw new ReportScriptExecutionException("The report declares the same function more than once.", function.Name);
        }
        var patterns = new Dictionary<string, string>(StringComparer.Ordinal);
        long size = 0;
        foreach (var entry in definition.Messages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pattern = messages.Pattern(entry.Key);
            size += entry.Key.Length + (long)pattern.Length;
            if (patterns.Count >= 4096 || size > 524288)
                throw new ReportScriptExecutionException("The Lua translation catalog exceeds the supported limits.");
            patterns.Add(entry.Key, pattern);
        }
        var setup = JsonSerializer.Serialize(new
        {
            sources,
            language = messages.Language,
            culture = messages.Culture.Name,
            currency = messages.Culture.NumberFormat.CurrencySymbol,
            patterns
        });
        if (!File.Exists(workerPath))
            throw new ReportScriptExecutionException("The Lua worker is unavailable.");
        var dotnet = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..",
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
        if (!File.Exists(dotnet))
            throw new ReportScriptExecutionException("The Lua worker is unavailable.");
        var info = new ProcessStartInfo(dotnet)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(workerPath)!
        };
        info.ArgumentList.Add(workerPath);
        // Do not pass host secrets, startup hooks, profiler settings or diagnostic endpoints to the worker.
        info.Environment.Clear();
        if (OperatingSystem.IsWindows()) info.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        info.Environment["DOTNET_EnableDiagnostics"] = "0";
        info.Environment["DOTNET_GCHeapHardLimit"] = "4000000"; // 64 MiB, hexadecimal
        if (!capacity.Wait(0, cancellationToken))
            throw new ReportScriptExecutionException("All Lua workers are busy.");
        try
        {
            _worker = Process.Start(info) ?? throw new ReportScriptExecutionException("The Lua worker is unavailable.");
        }
        catch
        {
            capacity.Release();
            throw;
        }
        _lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _lifetime.CancelAfter(TimeSpan.FromSeconds(30));
        _onCancellation = _lifetime.Token.Register(StopWorker, _worker);
        Exchange(setup, TimeSpan.FromSeconds(5));
    }

    private object? Exchange(string message, TimeSpan timeout)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_lifetime!.Token);
        deadline.CancelAfter(timeout);
        using var registration = deadline.Token.Register(StopWorker, _worker);
        try
        {
            _worker!.StandardInput.WriteLine(message);
            var response = _worker.StandardOutput.ReadLine();
            deadline.Token.ThrowIfCancellationRequested();
            if (response is null)
                throw new ReportScriptExecutionException("The Lua worker stopped before returning a result.");
            using var packet = JsonDocument.Parse(response);
            if (packet.RootElement.TryGetProperty("error", out var error))
                throw new ReportScriptExecutionException("The Lua function could not be evaluated.", error.GetString());
            var result = packet.RootElement.GetProperty("value");
            return result.ValueKind switch
            {
                JsonValueKind.Null => null,
                JsonValueKind.True or JsonValueKind.False => result.GetBoolean(),
                JsonValueKind.Number => result.GetDouble(),
                JsonValueKind.String => result.GetString(),
                _ => throw new ReportScriptExecutionException("The Lua worker returned an invalid result.")
            };
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new ReportScriptExecutionException(deadline.IsCancellationRequested
                ? "The Lua execution time limit was reached." : "The Lua worker stopped before returning a result.");
        }
    }

    private static object? ToScalar(object? value) => value switch
    {
        null or DBNull => null,
        bool or byte or sbyte or short or ushort or int or uint => value,
        long n when n is >= -9007199254740991 and <= 9007199254740991 => n,
        ulong n when n <= 9007199254740991 => n,
        double n when double.IsFinite(n) => n,
        float n when float.IsFinite(n) => n,
        decimal n when decimal.TryParse(((double)n).ToString("R", CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture, out var roundTrip) && n == roundTrip => n,
        string s when s.Length <= 16384 => s,
        DateTime d => d.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset d => d.ToString("O", CultureInfo.InvariantCulture),
        _ => throw new ReportScriptExecutionException("The report function arguments exceed the supported limits.")
    };

    private static void StopWorker(object? state)
    {
        try { ((Process)state!).Kill(); }
        catch (InvalidOperationException) { } // Already exited.
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _onCancellation.Dispose();
            _lifetime?.Dispose();
            if (_worker is null) return;
            try
            {
                StopWorker(_worker);
                _worker.WaitForExit(3000);
            }
            finally
            {
                _worker.Dispose();
                capacity.Release();
            }
        }
    }
}
