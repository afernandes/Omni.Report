namespace Reporting.Metadata;

/// <summary>The first stage that needs a report property.</summary>
public enum ReportEvaluationPhase
{
    /// <summary>Needed before measuring or positioning the occurrence.</summary>
    Layout,

    /// <summary>Needed only when painting the occurrence.</summary>
    Drawing,

    /// <summary>Resolving declarations and parameter defaults before opening a row source.</summary>
    Preparation,

    /// <summary>Configuring the physical page before the first row is placed.</summary>
    PageSetup,

    /// <summary>The report dataset is available for aggregates, before entering an individual row.</summary>
    ReportData,

    /// <summary>A row or group exists but has not yet been placed on its final page.</summary>
    Instance,
}
