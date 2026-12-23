namespace Reporting.Barcode.Gs1;

/// <summary>Payload-free diagnostic. Index is zero-based, or -1 for the whole symbol.</summary>
public sealed record Gs1Issue(string Code, string? Ai, int Index, string Message);
