namespace Reporting.Elements;

/// <summary>A literal or a report expression for one application identifier.</summary>
public sealed record Gs1Field(string Ai, string Value, bool IsExpression = false)
{
    /// <summary>Stable identity across edits and reordering.</summary>
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    /// <inheritdoc/>
    public override string ToString() => $"GS1 field ({Ai})";
}
