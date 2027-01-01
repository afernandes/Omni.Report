namespace Reporting.Layout.Internal;

internal sealed record PageDescriptor(int Length, int Width, int Height, string Sha256)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? WatermarkImageHash { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? FormImageHash { get; init; }

    // Each additional rectangle becomes an independent managed record and an array slot.
    // Charge a conservative logical budget, not just the stored coordinate bytes.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int AdditionalRectangles { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public long ExpansionCost => 256L * AdditionalRectangles;
}
