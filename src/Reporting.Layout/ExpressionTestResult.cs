namespace Reporting.Layout;

/// <summary>Labels for the available band occurrences and the result for the selected occurrence.</summary>
public sealed record ExpressionTestResult(IReadOnlyList<string> Records, string? Value, bool EmptyRegion, bool IsLimited)
{
    /// <summary>GS1 preflight for the selected occurrence.</summary>
    public Reporting.Barcode.Gs1.Gs1Data? Gs1 { get; init; }

    /// <summary>Resolved symbol settings for the selected occurrence in a barcode test.</summary>
    public Elements.BarcodeElement? Barcode { get; init; }

    /// <summary>Last matching rule index per declared property, including explicit clears.</summary>
    public IReadOnlyDictionary<string, int> WinningRules { get; init; } = new Dictionary<string, int>();

    /// <summary>Resolved element appearance before any draft rule.</summary>
    public Styling.Style? BaseStyle { get; init; }

    /// <summary>Effective style for a conditional format test.</summary>
    public Styling.Style? EffectiveStyle { get; init; }

    /// <summary>Zero-based rule indices, in application order.</summary>
    public IReadOnlyList<int> MatchedRules { get; init; } = [];

    /// <summary>True when the selected source has only schema-based sample values.</summary>
    public bool IsSimulated { get; init; }
}
