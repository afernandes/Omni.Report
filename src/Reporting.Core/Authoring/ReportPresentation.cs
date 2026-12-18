namespace Reporting.Authoring;

/// <summary>Visual density and ink usage of a generated business document.</summary>
public enum ReportPresentation
{
    /// <summary>Smaller type and shorter rows.</summary>
    Compact,
    /// <summary>Full accent headings.</summary>
    Corporate,
    /// <summary>Dark headings without background fills.</summary>
    Economical
}
