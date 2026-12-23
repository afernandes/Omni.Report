namespace Reporting.Barcode.Gs1;

/// <summary>A functional token is distinct from the ASCII group separator sent by a reader.</summary>
public sealed record Gs1Token
{
    private Gs1Token(string? data) => Data = data;
    public static Gs1Token Fnc1 { get; } = new((string?)null);
    internal static Gs1Token Text(string data) => new(data);
    public string? Data { get; }
    public bool IsFnc1 => Data is null;
    public override string ToString() => IsFnc1 ? "FNC1" : "Data";
}
