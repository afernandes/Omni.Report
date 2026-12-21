using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;

namespace Reporting.Components;

/// <summary>Opt-in rotation for external components projecting a native rotatable visual.</summary>
public abstract record RotatableReportComponentElement : ReportComponentElement, IRotationTarget
{
    /// <summary>Clockwise orientation of the projected content.</summary>
    [PropertyGrid(Category = "Appearance", Order = 12)]
    public double Angle { get; init; }

    /// <summary>Override for visuals that accept arbitrary clockwise angles.</summary>
    protected virtual bool AllowFreeRotation => false;

    bool IRotationTarget.SupportsFreeRotation => AllowFreeRotation;

    /// <inheritdoc />
    public ReportElement WithAngle(double angle) => this with { Angle = angle };

    /// <inheritdoc />
    public string? GetRotationError(bool beforeEvaluation = false)
    {
        if (beforeEvaluation && PropertyExpressions.ContainsKey(nameof(Angle))) return null;
        if (AllowFreeRotation)
            return TextRotation.IsSupported(Angle) ? null : "Text angle must be at least 0 and less than 360 degrees.";
        return QuarterTurn.IsSupported(Angle) ? null : "This component supports only 0, 90, 180 or 270 degrees.";
    }
}
