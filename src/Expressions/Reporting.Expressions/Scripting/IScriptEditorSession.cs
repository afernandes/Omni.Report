using System.Text.Json;

namespace Reporting.Expressions.Scripting;

/// <summary>A private language workspace. Documents are addressed by their index in the supplied snapshot.</summary>
public interface IScriptEditorSession : IAsyncDisposable
{
    /// <summary>Raised when new diagnostics arrive for a document.</summary>
    event Action<int>? DiagnosticsChanged;
    /// <summary>Replaces a document with the latest editor snapshot.</summary>
    Task UpdateAsync(int document, string source, CancellationToken cancellationToken);
    /// <summary>Returns LSP-shaped data with zero-based coordinates. Definitions use a document index instead of a URI.</summary>
    Task<JsonElement?> QueryAsync(ScriptEditorQuery query, int document, int line, int character, CancellationToken cancellationToken);
}
