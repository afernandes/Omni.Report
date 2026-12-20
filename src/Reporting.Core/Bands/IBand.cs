using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Bands;

/// <summary>Common surface for any band.</summary>
public interface IBand
{
    /// <summary>The role this band plays in the layout.</summary>
    BandKind Kind { get; }

    /// <summary>Declared height. May grow or shrink at render when the band allows it.</summary>
    Unit Height { get; }

    /// <summary>Literal visibility when no expression is bound.</summary>
    bool Visible { get; }

    /// <summary>Expression bindings evaluated for this band occurrence.</summary>
    EquatableDictionary<string, string> PropertyExpressions { get; }

    /// <summary>Rules for this section. Group containers render their header and footer separately.</summary>
    EquatableArray<Styling.ConditionalFormat> ConditionalFormats => default;

    /// <summary>The elements drawn inside the band, positioned relative to its top-left corner.</summary>
    EquatableArray<ReportElement> Elements { get; }
}
