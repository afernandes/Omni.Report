namespace Reporting.Layout.Internal;

internal sealed record PageDescriptor(int Length, int Width, int Height, string Sha256)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? WatermarkImageHash { get; init; }
}
