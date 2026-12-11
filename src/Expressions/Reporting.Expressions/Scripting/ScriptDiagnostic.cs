namespace Reporting.Expressions.Scripting;

/// <summary>A source diagnostic with one-based editor coordinates.</summary>
public sealed record ScriptDiagnostic(string Message, int Line, int Column);
