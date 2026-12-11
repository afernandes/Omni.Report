namespace Reporting.Expressions.Scripting;

/// <summary>Optional authoring support for one version of a report scripting language.</summary>
public interface IReportScriptProvider
{
    /// <summary>Stable identifier stored with the source.</summary>
    string LanguageId { get; }
    /// <summary>Format version supported by this provider.</summary>
    int Version { get; }
    /// <summary>Name presented to authors.</summary>
    string DisplayName { get; }
    /// <summary>Initial source for an empty report.</summary>
    string NewBlockSource { get; }
    /// <summary>Checks syntax without invoking report code.</summary>
    ScriptDiagnostic? Validate(string source);
    /// <summary>Whether a language server is configured and available.</summary>
    bool HasLanguageService { get; }
    /// <summary>Describes report functions available for insertion without executing the source.</summary>
    Task<IReadOnlyList<ExpressionFunctionExample>> DescribeFunctionsAsync(IReadOnlyList<string> sources, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ExpressionFunctionExample>>([]);
    /// <summary>Opens a private workspace for the supplied blocks.</summary>
    Task<IScriptEditorSession> OpenEditorAsync(IReadOnlyList<string> sources, CancellationToken cancellationToken);
}
