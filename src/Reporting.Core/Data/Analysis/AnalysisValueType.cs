namespace Reporting.Data;

/// <summary>Expected scalar type of a projected value. Null is allowed for every type.</summary>
public enum AnalysisValueType
{
    /// <summary>Keep the type produced by the expression.</summary>
    Auto,
    /// <summary>Literal text, including identifiers.</summary>
    Text,
    /// <summary>Whole number.</summary>
    Integer,
    /// <summary>Decimal or floating-point number.</summary>
    Number,
    /// <summary>Calendar date or timestamp.</summary>
    DateTime,
    /// <summary>Logical value.</summary>
    Boolean
}
