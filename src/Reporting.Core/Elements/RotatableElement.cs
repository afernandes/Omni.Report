using Reporting.Geometry;
using Reporting.Metadata;

namespace Reporting.Elements;

/// <summary>Controls with an independently oriented content box.</summary>
public abstract record RotatableElement : ReportElement, IRotationTarget
{
    /// <summary>Clockwise content orientation in degrees. The border and fill remain axis-aligned.</summary>
    [PropertyGrid(Category = "Appearance", Order = 12)]
    public double Angle { get; init; }

    /// <summary>Whether the content can be drawn between quarter turns.</summary>
    protected virtual bool AllowFreeRotation => false;

    bool IRotationTarget.SupportsFreeRotation => AllowFreeRotation;

    /// <inheritdoc />
    public ReportElement WithAngle(double angle) => this with { Angle = angle };

    /// <summary>Checks the effective layout after evaluating per-record properties.</summary>
    /// <param name="beforeEvaluation">Skip properties that still depend on a record.</param>
    public virtual string? GetRotationError(bool beforeEvaluation = false)
    {
        if (beforeEvaluation && PropertyExpressions.ContainsKey(nameof(Angle))) return null;
        return QuarterTurn.IsSupported(Angle) ? null : "Images and codes support only 0, 90, 180 or 270 degrees.";
    }
}
