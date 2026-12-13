using Reporting.Geometry;
using Reporting.Metadata;

namespace Reporting.Styling;

/// <summary>Visual style applied to a <c>ReportElement</c>. All properties are optional —
/// unset (null) means "inherit from parent or use renderer default".</summary>
/// <remarks>The scalar/enum properties carry <see cref="PropertyGridAttribute"/> so they can be
/// FLATTENED into an element's metadata grid when the element exposes its <c>Style</c> via
/// <c>[PropertyGrid(Nested = true)]</c>. Font/Border/Padding are complex records edited by dedicated
/// editors, so they're not flattened here.</remarks>
public sealed record Style(
    [property: PropertyGrid(Category = "Appearance", Order = 0, Label = "Font", Editor = "font")]
    Font? Font = null,
    [property: PropertyGrid(Category = "Appearance", Order = 1, Label = "Text color")]
    [property: DrawingProperty]
    Color? ForeColor = null,
    [property: PropertyGrid(Category = "Appearance", Order = 2, Label = "Background color")]
    [property: DrawingProperty]
    Color? BackgroundColor = null,
    [property: PropertyGrid(Category = "Border", Order = 10, Label = "Border", Editor = "border")]
    [property: DrawingProperty]
    Border? Border = null,
    [property: PropertyGrid(Category = "Border", Order = 11, Label = "Padding", Editor = "padding")]
    Thickness? Padding = null,
    [property: PropertyGrid(Category = "Appearance", Order = 5, Label = "Horizontal alignment", Editor = "h-align")]
    HorizontalAlignment HorizontalAlignment = HorizontalAlignment.Left,
    [property: PropertyGrid(Category = "Appearance", Order = 6, Label = "Vertical alignment", Editor = "v-align")]
    VerticalAlignment VerticalAlignment = VerticalAlignment.Top,
    [property: PropertyGrid(Category = "Appearance", Order = 7, Label = "Word wrap")]
    bool WordWrap = true,
    [property: PropertyGrid(Category = "Appearance", Order = 9, Label = "Format", Editor = "format-preset")]
    string? Format = null,
    // Complex record (like Font/Border) — edited by a dedicated editor, NOT flattened into the metadata grid.
    [property: DrawingProperty] BackgroundImage? BackgroundImage = null,
    // Gradient fill (RDL-aligned): when BackgroundGradient != None, the fill blends BackgroundColor (start) → BackgroundGradientEndColor
    // (end) along the direction. These are flattened scalar/enum props so the metadata grid edits them with the
    // existing color-picker + enum editors (no dedicated editor needed). Kept at the END to preserve positional ctor compat.
    [property: PropertyGrid(Category = "Appearance", Order = 3, Label = "Background color (end)")]
    [property: DrawingProperty]
    Color? BackgroundGradientEndColor = null,
    [property: PropertyGrid(Category = "Appearance", Order = 4, Label = "Gradient")]
    [property: DrawingProperty]
    BackgroundGradientType BackgroundGradient = BackgroundGradientType.None,
    // Name of a report-level named style this one inherits from (SSRS Style[@Name] reuse). The named style is the
    // base; this Style's own set members overlay it. Resolved at render via the report's NamedStyles table. Not a
    // visual prop, so not flattened into the metadata grid.
    string? BasedOn = null,
    [property: PropertyGrid(Category = "Appearance", Order = 5, Label = "Gradient angle (°)")]
    [property: DrawingProperty]
    int BackgroundGradientAngle = 0)
{
    /// <summary>A style with every member unset, i.e. "inherit everything". This is what an element
    /// carries until something is declared on it — the null members are meaningful, not missing.</summary>
    public static readonly Style Default = new();
}
