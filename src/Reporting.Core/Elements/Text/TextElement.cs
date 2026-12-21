using Reporting.Geometry;

namespace Reporting.Elements;

/// <summary>Text controls with a fixed outer box and an independently oriented caption.</summary>
public abstract record TextElement : RotatableElement
{
    /// <inheritdoc />
    protected override bool AllowFreeRotation => true;

    /// <inheritdoc />
    public override string? GetRotationError(bool beforeEvaluation = false)
    {
        if (beforeEvaluation && PropertyExpressions.ContainsKey(nameof(Angle))) return null;
        return TextRotation.IsSupported(Angle) ? null : "Text angle must be at least 0 and less than 360 degrees.";
    }
}
