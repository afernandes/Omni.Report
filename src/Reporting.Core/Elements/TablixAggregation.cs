namespace Reporting.Elements;

/// <summary>Specifies how to aggregate records at a matrix intersection.</summary>
public enum TablixAggregation
{
    /// <summary>Adds the numeric expression values.</summary>
    Sum,

    /// <summary>Counts records whose expression value is non-null.</summary>
    Count,
}
