namespace Reporting.Serialization;

/// <summary>A strict RDL migration was rejected before publishing its result.</summary>
public sealed class RdlMigrationException : FormatException
{
    public RdlMigrationException(IReadOnlyList<string> diagnostics)
        : base("RDL migration rejected: " + string.Join(" | ", diagnostics))
    {
        Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
    }

    public IReadOnlyList<string> Diagnostics { get; }
}
