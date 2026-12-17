namespace Reporting.Elements;

/// <summary>Input semantics for a single inline value.</summary>
public enum TextRunKind
{
    /// <summary>Text containing optional report placeholders.</summary>
    Template,
    /// <summary>Exact text, including braces.</summary>
    Literal,
    /// <summary>A single expression evaluated in the current row.</summary>
    Expression
}
