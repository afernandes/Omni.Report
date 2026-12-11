
namespace Reporting.Expressions.Roslyn;

/// <summary>
/// Entry point for the opt-in Roslyn code feature. Produces a resolver wired into
/// <see cref="ExpressionEvaluator.CodeFunctionResolver"/> (or
/// <c>PaginationRequest.CodeFunctionResolver</c>) so report expressions can call
/// <c>Code.MethodName(...)</c>.
/// </summary>
/// <remarks>
/// Resolver delegates keep their evaluator alive; releasing them permits collection and unloading.
/// For deterministic lifetime, construct and dispose <see cref="RoslynCodeEvaluator"/> explicitly.
/// <b>Security:</b> enabling this compiles and runs arbitrary C# embedded in the report. Only use
/// it with report definitions you trust. See <see cref="RoslynCodeEvaluator"/>.
/// </remarks>
public static class RoslynCode
{
    /// <summary>Compiles a single C# code block (helper method declarations) and returns a
    /// resolver. The methods become callable as <c>Code.MethodName(...)</c> in expressions.</summary>
    public static Func<string, object?[], object?> CreateResolver(string codeSource)
        => new RoslynCodeEvaluator(codeSource).Invoke;

    /// <summary>Builds a resolver from the report's <see cref="ReportScript"/>s (concatenating their
    /// sources), or <c>null</c> when the report declares none — after the host has authorized the origin of this definition:
    /// <c>req.CodeFunctionResolver = RoslynCode.CreateResolver(trustedReportScripts)</c>.</summary>
    public static Func<string, object?[], object?>? CreateResolver(IEnumerable<ReportScript> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var sources = modules
            .Select(c => c.LanguageId == "CSharp" && c.Version == 1
                ? c.Source
                : throw new NotSupportedException($"Roslyn cannot execute {c.LanguageId} version {c.Version}."))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();
        return sources.Count == 0 ? null : new RoslynCodeEvaluator(string.Join("\n", sources)).Invoke;
    }
}
