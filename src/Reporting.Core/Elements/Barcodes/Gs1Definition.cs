namespace Reporting.Elements;

/// <summary>Explicit GS1 content. Empty fields select parenthesized input from the barcode content.</summary>
public sealed record Gs1Definition
{
    /// <summary>Data syntax independent of the physical carrier.</summary>
    public Gs1Format Format { get; init; } = Gs1Format.ElementString;

    /// <summary>Additional application constraints.</summary>
    public BarcodeApplicationProfile Profile { get; init; }

    /// <summary>Ordered fields evaluated separately for every occurrence.</summary>
    public Common.EquatableArray<Gs1Field> Fields { get; init; }
}
