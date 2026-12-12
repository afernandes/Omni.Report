namespace Reporting.Authoring;

/// <summary>Editable starting layouts shared by Code First and visual authoring.</summary>
public enum ReportTemplate
{
    /// <summary>An empty canvas.</summary>
    Blank,
    /// <summary>A header and one row per record.</summary>
    Tabular,
    /// <summary>A group heading and optional totals.</summary>
    Grouped,
    /// <summary>A two-axis pivot table.</summary>
    Matrix,
    /// <summary>A sheet of labels.</summary>
    Labels,
    /// <summary>One child band per related collection.</summary>
    MasterDetail,
    /// <summary>A continuous 80 mm receipt.</summary>
    Thermal,
    /// <summary>An itemized invoice with a total.</summary>
    Invoice,
}
