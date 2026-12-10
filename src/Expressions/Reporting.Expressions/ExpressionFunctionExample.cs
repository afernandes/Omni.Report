namespace Reporting.Expressions;

/// <summary>Authoring metadata and an executable example for a supported report operation.</summary>
public sealed record ExpressionFunctionExample(string Category, string Name, string Signature, string Example, string Description);
