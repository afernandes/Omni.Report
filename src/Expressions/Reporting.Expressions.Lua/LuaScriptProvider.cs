using System.Globalization;
using System.Text.RegularExpressions;
using MoonSharp.Interpreter;
using Reporting.Expressions.Scripting;

namespace Reporting.Expressions.Lua;

/// <summary>Static Lua 5.2 authoring with MoonSharp and an optional host-installed LuaLS executable.</summary>
public sealed class LuaScriptProvider : IReportScriptProvider
{
    internal const int MaxSourceLength = 64 * 1024;
    private readonly string? _executable;
    private readonly SemaphoreSlim _sessions;

    /// <summary>Creates a provider with optional LuaLS support and a concurrent session limit.</summary>
    public LuaScriptProvider(string? languageServerPath = null, int maxSessions = 4)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSessions, 1);
        if (languageServerPath is not null && !Path.IsPathFullyQualified(languageServerPath))
        {
            throw new ArgumentException("An absolute language server path is required.", nameof(languageServerPath));
        }
        _executable = languageServerPath;
        _sessions = new SemaphoreSlim(maxSessions);
    }

    /// <inheritdoc/>
    public string LanguageId => "lua";
    /// <inheritdoc/>
    public int Version => 1;
    /// <inheritdoc/>
    public string DisplayName => "Lua";
    /// <inheritdoc/>
    public string NewBlockSource => "---@param quantity integer\n---@return string\nfunction DeliveryLabel(quantity)\n    if quantity == 0 then return \"Backorder\" end\n    return \"Ready\"\nend\n";
    /// <inheritdoc/>
    public bool HasLanguageService => _executable is not null && File.Exists(_executable);

    /// <inheritdoc/>
    public ScriptDiagnostic? Validate(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length > MaxSourceLength)
        {
            return new("The script exceeds the source limit.", 1, 1);
        }
        try
        {
            new Script(CoreModules.None).LoadString(source, codeFriendlyName: "Report");
            return null;
        }
        catch (SyntaxErrorException ex)
        {
            var message = ex.DecoratedMessage ?? ex.Message;
            var location = Regex.Match(message, @"\((\d+),(\d+)");
            return location.Success
                ? new(message, int.Parse(location.Groups[1].Value, CultureInfo.InvariantCulture),
                    int.Parse(location.Groups[2].Value, CultureInfo.InvariantCulture) + 1)
                : new(message, 1, 1);
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<ExpressionFunctionExample>> DescribeFunctionsAsync(IReadOnlyList<string> sources, CancellationToken cancellationToken)
        => Task.FromResult(LuaFunctionCatalog.Read(sources, cancellationToken));

    /// <inheritdoc/>
    public async Task<IScriptEditorSession> OpenEditorAsync(IReadOnlyList<string> sources, CancellationToken cancellationToken)
    {
        if (!HasLanguageService)
        {
            throw new InvalidOperationException("Lua language server is unavailable.");
        }
        if (sources.Count is < 1 or > 64 || sources.Any(s => s.Length > MaxSourceLength) || sources.Sum(s => (long)s.Length) > MaxSourceLength * 8)
        {
            throw new ArgumentException("The script workspace exceeds the editing limit.", nameof(sources));
        }
        if (!await _sessions.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("All script editing sessions are busy.");
        }
        try
        {
            return await LuaEditorSession.StartAsync(_executable!, sources, _sessions, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            _sessions.Release();
            throw;
        }
    }
}
