namespace Reporting.Authoring;

/// <summary>A grouping or sorting key in priority order.</summary>
public sealed record BlueprintKey(string Field, bool Descending = false);
