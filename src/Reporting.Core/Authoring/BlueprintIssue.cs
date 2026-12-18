namespace Reporting.Authoring;

/// <summary>Stable diagnostic with an option path and a localizable message.</summary>
public sealed record BlueprintIssue(string Code, string Path, string Message, string? Field = null, bool IsError = true);
