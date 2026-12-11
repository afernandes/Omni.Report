namespace Reporting.Expressions;

/// <summary>Index of the source module and one-based position of a function declaration.</summary>
public sealed record ScriptFunctionLocation(int Document, int Line, int Column);
