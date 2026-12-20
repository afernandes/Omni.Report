namespace Reporting.Layout;

/// <summary>A direct or inherited dependency, with the enclosing canvas element when available.</summary>
public sealed record StyleUsage(string Path, string? ElementId, bool Inherited);
