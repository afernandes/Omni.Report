using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Lua.Syntax;

namespace Reporting.Expressions.Lua;

internal static class LuaFunctionCatalog
{
    private static readonly LuaParseOptions Options = new(LuaSyntaxOptions.Lua52);

    internal static IReadOnlyList<ExpressionFunctionExample> Read(IReadOnlyList<string> sources, CancellationToken cancellationToken, bool requireValidSource = false)
    {
        if (sources.Count > 64 || sources.Any(s => s.Length > LuaScriptProvider.MaxSourceLength)
            || sources.Sum(s => (long)s.Length) > LuaScriptProvider.MaxSourceLength * 8)
        {
            throw new ArgumentException("The script workspace exceeds the editing limit.", nameof(sources));
        }

        var functions = new List<ExpressionFunctionExample>();
        for (int index = 0; index < sources.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tree = LuaSyntaxTree.ParseText(sources[index], Options, cancellationToken: cancellationToken);
            var root = (CompilationUnitSyntax)tree.GetRoot(cancellationToken);
            if (requireValidSource && root.ContainsDiagnostics)
            {
                throw new Scripting.ReportScriptExecutionException("The Lua module has invalid syntax.",
                    tree.GetDiagnostics(cancellationToken).FirstOrDefault()?.ToString());
            }
            var locals = new HashSet<string>(StringComparer.Ordinal);
            foreach (var statement in root.Statements.Statements)
            {
                if (statement is LocalVariableDeclarationStatementSyntax variables)
                    locals.UnionWith(variables.Names.Select(variable => variable.IdentifierName.ToString()));
                if (statement is LocalFunctionDeclarationStatementSyntax localFunction)
                    locals.Add(localFunction.Name.ToString());
                if (statement is not FunctionDeclarationStatementSyntax function || function.Name is not SimpleFunctionNameSyntax name
                    || name.IsMissing || function.Parameters.ContainsDiagnostics || locals.Contains(name.ToString()))
                {
                    continue;
                }
                var position = tree.GetLineSpan(name.Span, cancellationToken).StartLinePosition;
                var arguments = string.Join(", ", function.Parameters.Parameters.Select(parameter => parameter.ToString()));
                string qualified = "Code." + name;
                string signature = $"{qualified}({arguments})";
                functions.Add(new("Report functions", qualified, signature, signature, "Declared in report code.")
                {
                    Declaration = new(index, position.Line + 1, position.Character + 1)
                });
            }
        }
        return functions;
    }
}
