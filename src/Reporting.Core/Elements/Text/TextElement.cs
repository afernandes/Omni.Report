using Reporting.Geometry;
using Reporting.Metadata;

namespace Reporting.Elements;

/// <summary>Text controls with a fixed outer box and an independently oriented caption.</summary>
public abstract record TextElement : ReportElement
{
    /// <summary>Clockwise text orientation in degrees. The border and fill remain axis-aligned.</summary>
    [PropertyGrid(Category = "Appearance", Order = 12)]
    public double Angle { get; init; }

    /// <summary>Checks the effective layout after evaluating per-record properties.</summary>
    /// <param name="beforeEvaluation">Skip properties that still depend on a record.</param>
    public virtual string? GetRotationError(bool beforeEvaluation = false)
    {
        if (beforeEvaluation && PropertyExpressions.ContainsKey(nameof(Angle))) return null;
        return TextRotation.IsSupported(Angle) ? null : "Text angle must be 0, 90, 180 or 270 degrees.";
    }
}
