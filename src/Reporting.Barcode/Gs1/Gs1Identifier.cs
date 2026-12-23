namespace Reporting.Barcode.Gs1;

/// <summary>Supported application identifier and its element string constraints.</summary>
public sealed record Gs1Identifier(string Ai, string Name, int MaximumLength, bool PredefinedLength, bool RequiresGtin);
