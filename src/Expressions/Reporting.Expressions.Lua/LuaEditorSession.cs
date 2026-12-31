using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Reporting.Expressions.Scripting;
using StreamJsonRpc;

namespace Reporting.Expressions.Lua;

internal sealed class LuaEditorSession : IScriptEditorSession
{
    private readonly DirectoryInfo _workspace;
    private readonly Process _process;
    private readonly JsonRpc _rpc;
    private readonly string[] _uris;
    private readonly string[] _texts;
    private readonly int[] _versions;
    private readonly SemaphoreSlim _capacity;
    private readonly SemaphoreSlim _edits = new(1);
    private readonly ConcurrentDictionary<int, JsonElement> _diagnostics = new();
    private int _disposed;
    public event Action<int>? DiagnosticsChanged;

    private LuaEditorSession(DirectoryInfo workspace, Process process, IReadOnlyList<string> sources, SemaphoreSlim capacity)
    {
        _workspace = workspace;
        _process = process;
        _capacity = capacity;
        _texts = sources.ToArray();
        _versions = Enumerable.Repeat(1, sources.Count).ToArray();
        _uris = Enumerable.Range(0, sources.Count)
            .Select(i => new Uri(Path.Combine(workspace.FullName, $"block-{i}.lua")).AbsoluteUri).ToArray();
        var handler = new HeaderDelimitedMessageHandler(process.StandardInput.BaseStream, process.StandardOutput.BaseStream, new SystemTextJsonFormatter());
        _rpc = new JsonRpc(handler);
        var callback = typeof(LuaEditorSession).GetMethod(nameof(OnDiagnostics), BindingFlags.Instance | BindingFlags.NonPublic)!;
        _rpc.AddLocalRpcMethod(callback, this, new JsonRpcMethodAttribute("textDocument/publishDiagnostics") { UseSingleObjectParameterDeserialization = true });
        _rpc.StartListening();
    }

    internal static async Task<LuaEditorSession> StartAsync(string executable, IReadOnlyList<string> sources,
        SemaphoreSlim capacity, CancellationToken cancellationToken)
    {
        var workspace = Directory.CreateTempSubdirectory("omnireport-lua-");
        Process? process = null;
        LuaEditorSession? session = null;
        try
        {
            var libraries = new[] { "basic", "bit", "bit32", "coroutine", "debug", "ffi", "io", "jit", "math", "os", "package", "string", "table", "table.clear", "table.new", "utf8" };
            var settings = new Dictionary<string, object>
            {
                ["runtime.version"] = "Lua 5.2",
                ["runtime.builtin"] = libraries.ToDictionary(k => k, _ => "disable"),
                ["workspace.checkThirdParty"] = false,
                ["workspace.library"] = Array.Empty<string>(),
                ["workspace.useGitIgnore"] = false,
                ["workspace.ignoreDir"] = new[] { "logs", "meta" },
                ["diagnostics.workspaceDelay"] = 0,
                ["telemetry.enable"] = false
            };
            await File.WriteAllTextAsync(Path.Combine(workspace.FullName, ".luarc.json"), JsonSerializer.Serialize(settings), cancellationToken).ConfigureAwait(false);
            const string declarations = """
                ---@meta
                ---@type { Language: string, Culture: string }
                Report = {}
                ---@param key string
                ---@param ... string|number|boolean
                ---@return string
                function Tr(key, ...) end
                """;
            await File.WriteAllTextAsync(Path.Combine(workspace.FullName, "report-api.lua"), declarations,
                cancellationToken).ConfigureAwait(false);
            var start = new ProcessStartInfo(executable)
            {
                WorkingDirectory = workspace.FullName,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            start.ArgumentList.Add("--stdio");
            start.ArgumentList.Add("--logpath=" + Path.Combine(workspace.FullName, "logs"));
            start.ArgumentList.Add("--metapath=" + Path.Combine(workspace.FullName, "meta"));
            process = Process.Start(start) ?? throw new InvalidOperationException("LuaLS did not start.");
            process.BeginErrorReadLine();
            session = new(workspace, process, sources, capacity);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            var uri = new Uri(workspace.FullName + Path.DirectorySeparatorChar).AbsoluteUri;
            await session._rpc.InvokeWithParameterObjectAsync<JsonElement>("initialize", new
            {
                processId = Environment.ProcessId,
                rootUri = uri,
                workspaceFolders = new[] { new { uri, name = "Report" } },
                capabilities = new
                {
                    textDocument = new
                    {
                        documentSymbol = new { hierarchicalDocumentSymbolSupport = true },
                        hover = new { contentFormat = new[] { "plaintext" } },
                        completion = new { completionItem = new { snippetSupport = false } }
                    }
                }
            }, timeout.Token).ConfigureAwait(false);
            await session._rpc.NotifyWithParameterObjectAsync("initialized", new { }).ConfigureAwait(false);
            for (int i = 0; i < sources.Count; i++)
            {
                await session._rpc.NotifyWithParameterObjectAsync("textDocument/didOpen", new
                {
                    textDocument = new { uri = session._uris[i], languageId = "lua", version = 1, text = sources[i] }
                }).WaitAsync(timeout.Token).ConfigureAwait(false);
            }
            // LuaLS answers hover early with a loading message. Document symbols wait for workspace indexing.
            await session.QueryAsync(ScriptEditorQuery.Symbols, 0, 0, 0, timeout.Token).ConfigureAwait(false);
            return session;
        }
        catch
        {
            session?._rpc.Dispose();
            await StopAsync(process, workspace).ConfigureAwait(false);
            throw;
        }
    }

    private int FindDocument(string? uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var target))
        {
            return -1;
        }
        if (!target.IsFile)
        {
            return -1;
        }
        // LuaLS encodes the drive colon and lowercases its letter on Windows.
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return Array.FindIndex(_uris, item => string.Equals(Uri.UnescapeDataString(new Uri(item).AbsolutePath).TrimStart('/'),
            Uri.UnescapeDataString(target.AbsolutePath).TrimStart('/'), comparison));
    }

    private void OnDiagnostics(JsonElement notification)
    {
        int index = FindDocument(notification.GetProperty("uri").GetString());
        if (index < 0 || (notification.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out int n) && n != Volatile.Read(ref _versions[index])))
        {
            return;
        }
        _diagnostics[index] = notification.GetProperty("diagnostics").Clone();
        DiagnosticsChanged?.Invoke(index);
    }

    public async Task UpdateAsync(int document, string source, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)document, (uint)_uris.Length);
        if (source.Length > LuaScriptProvider.MaxSourceLength)
        {
            throw new ArgumentException("The script exceeds the source limit.", nameof(source));
        }
        await _edits.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_texts[document] == source)
            {
                return;
            }
            if (_texts.Sum(text => (long)text.Length) - _texts[document].Length + source.Length > LuaScriptProvider.MaxSourceLength * 8)
            {
                throw new ArgumentException("The script workspace exceeds the editing limit.", nameof(source));
            }
            int version = Interlocked.Increment(ref _versions[document]);
            _diagnostics.TryRemove(document, out _);
            await _rpc.NotifyWithParameterObjectAsync("textDocument/didChange", new
            {
                textDocument = new { uri = _uris[document], version },
                contentChanges = new[] { new { text = source } }
            }).WaitAsync(cancellationToken).ConfigureAwait(false);
            _texts[document] = source;
        }
        finally { _edits.Release(); }
    }

    public async Task<JsonElement?> QueryAsync(ScriptEditorQuery query, int document, int line, int character, CancellationToken cancellationToken)
    {
        if ((uint)document >= (uint)_uris.Length || line < 0 || character < 0)
        {
            return null;
        }
        if (query == ScriptEditorQuery.Diagnostics)
        {
            return _diagnostics.TryGetValue(document, out var diagnostics) ? diagnostics : null;
        }
        var method = query switch
        {
            ScriptEditorQuery.Hover => "hover",
            ScriptEditorQuery.Completion => "completion",
            ScriptEditorQuery.Definition => "definition",
            ScriptEditorQuery.Symbols => "documentSymbol",
            _ => throw new ArgumentOutOfRangeException(nameof(query))
        };
        var textDocument = new { uri = _uris[document] };
        object parameters = query == ScriptEditorQuery.Symbols ? new { textDocument } : new { textDocument, position = new { line, character } };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var result = await _rpc.InvokeWithParameterObjectAsync<JsonElement?>("textDocument/" + method, parameters, timeout.Token).ConfigureAwait(false);
        if (query != ScriptEditorQuery.Definition || result is not { } locations)
        {
            return result;
        }
        var targets = new List<object>();
        foreach (var location in locations.ValueKind == JsonValueKind.Array ? locations.EnumerateArray().ToArray() : [locations])
        {
            int target = location.TryGetProperty("uri", out var uri) ? FindDocument(uri.GetString()) : -1;
            if (target >= 0)
            {
                targets.Add(new { document = target, range = location.GetProperty("range") });
            }
        }
        return JsonSerializer.SerializeToElement(targets);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }
        try
        {
            _rpc.Dispose();
            await StopAsync(_process, _workspace).ConfigureAwait(false);
        }
        finally { _capacity.Release(); }
    }

    private static async Task StopAsync(Process? process, DirectoryInfo workspace)
    {
        try
        {
            if (process is not null && !process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            process?.Dispose();
            // The directory is created privately for this session; the host never supplies its path.
            workspace.Delete(recursive: true);
        }
    }
}
