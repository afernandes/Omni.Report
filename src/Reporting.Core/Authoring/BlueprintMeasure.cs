using Reporting.Elements;

namespace Reporting.Authoring;

/// <summary>One matrix value. Count with no field counts rows, including null values.</summary>
public sealed record BlueprintMeasure(string? Field, string Title,
    TablixAggregation Aggregation = TablixAggregation.Sum, string? Format = null, bool ConfirmNumeric = false);
