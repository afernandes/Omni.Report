using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Bands;

/// <summary>The detail band prints once when unbound, or once per available row when bound.</summary>
/// <remarks>
/// <para>RDL-compatible additions:
/// <list type="bullet">
/// <item><see cref="NoRowsMessage"/> — text displayed centered when the bound data source is
/// empty. Mirrors RDL <c>&lt;NoRows&gt;</c>.</item>
/// <item><see cref="FilterExpression"/> — boolean expression evaluated per row; rows
/// where it is false are skipped. Mirrors RDL <c>&lt;Filters&gt;</c>.</item>
/// <item><see cref="SortExpressions"/> — stable sort applied to rows before iteration.
/// Mirrors RDL <c>&lt;SortExpressions&gt;</c>.</item>
/// <item><see cref="PageBreak"/> — break around the band's emission.</item>
/// </list>
/// </para>
/// </remarks>
public sealed record DetailBand(
    Unit Height,
    EquatableArray<ReportElement> Elements,
    bool Visible = true,
    EquatableDictionary<string, string> PropertyExpressions = default,
    bool CanGrow = false,
    bool CanShrink = false,
    EquatableArray<SubDetailBand> SubDetails = default,
    [property: System.ComponentModel.Localizable(true)] string? NoRowsMessage = null,
    string? FilterExpression = null,
    EquatableArray<SortDescriptor> SortExpressions = default,
    PageBreak PageBreak = PageBreak.None,
    // A named dataset drives detail iteration. An unbound detail has one virtual row with no fields.
    string? DataSetName = null,
    [property: Reporting.Metadata.DrawingProperty]
    Reporting.Styling.Color? BackgroundColor = null,
    EquatableArray<Reporting.Styling.ConditionalFormat> ConditionalFormats = default)
    : IBand
{
    /// <summary>Always <see cref="BandKind.Detail"/>.</summary>
    public BandKind Kind => BandKind.Detail;

    /// <summary>A zero-height detail band with no elements.</summary>
    public static readonly DetailBand Empty = new(Unit.Zero, EquatableArray<ReportElement>.Empty);
}
