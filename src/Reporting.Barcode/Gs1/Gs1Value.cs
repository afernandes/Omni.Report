namespace Reporting.Barcode.Gs1;

/// <summary>A resolved field. Dates are accepted without time zone conversion.</summary>
public sealed record Gs1Value(string Ai, object? Value)
{
    public override string ToString() => $"GS1 field ({Ai})";
}
