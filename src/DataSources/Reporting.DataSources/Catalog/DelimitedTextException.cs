namespace Reporting.DataSources;

/// <summary>Safe import diagnostic containing only a physical line and a stable reason.</summary>
public sealed class DelimitedTextException(int line, string reason)
    : IOException($"Line {line}: {reason}")
{
    /// <summary>First physical line of the invalid record.</summary>
    public int Line { get; } = line;

    /// <summary>English diagnostic key without record content.</summary>
    public string Reason { get; } = reason;
}
