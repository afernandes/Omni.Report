namespace Reporting.Elements;

/// <summary>Describes clockwise content rotation without changing the outer layout box.</summary>
public interface IRotationTarget
{
    /// <summary>Clockwise orientation in degrees.</summary>
    double Angle { get; }

    /// <summary>Whether this content type supports angles between quarter turns.</summary>
    bool SupportsFreeRotation { get; }

    /// <summary>Returns an immutable copy with a new literal angle.</summary>
    ReportElement WithAngle(double angle);

    /// <summary>Checks the selected orientation against the effective layout.</summary>
    string? GetRotationError(bool beforeEvaluation = false);
}
