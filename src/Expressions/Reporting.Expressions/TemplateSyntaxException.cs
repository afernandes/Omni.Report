namespace Reporting.Expressions;

/// <summary>Identifies a brace that could not be matched while reading a text template.</summary>
public sealed class TemplateSyntaxException : FormatException
{
    internal TemplateSyntaxException(char brace, int index)
        : base(brace == '{' ? $"Unterminated template placeholder at index {index}." : $"Unexpected '}}' at index {index}.")
    {
        Brace = brace;
        Index = index;
    }

    /// <summary>The unmatched opening or closing brace.</summary>
    public char Brace { get; }

    /// <summary>Zero-based position of the brace in the original template.</summary>
    public int Index { get; }
}
