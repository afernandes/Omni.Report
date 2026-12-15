using Reporting.Geometry;

namespace Reporting.Paper;

/// <summary>Physical sheet and printable area shared by drawing devices.</summary>
/// <param name="Paper">The paper dimensions.</param>
/// <param name="Orientation">The sheet orientation.</param>
/// <param name="Margins">Space reserved along each edge.</param>
public record PhysicalPageSetup(
    PaperSize Paper,
    Orientation Orientation = Orientation.Portrait,
    Thickness Margins = default)
{
    /// <summary>Optional page decoration, independent of bands, data and pagination.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PageWatermark? Watermark { get; init; }

    /// <summary>A4 portrait with uniform 20 mm margins — a sane default for a new report.</summary>
    public static readonly PhysicalPageSetup A4Portrait = new(
        PaperSize.A4,
        Orientation.Portrait,
        Thickness.Uniform(Unit.FromMm(20)));

    /// <summary>Effective page width after orientation but before margins.</summary>
    public Unit PageWidth => Orientation == Orientation.Portrait ? Paper.Width : Paper.Height;

    /// <summary>Effective page height after orientation but before margins.</summary>
    public Unit PageHeight => Orientation == Orientation.Portrait ? Paper.Height : Paper.Width;

    /// <summary>Usable width — page width minus the left and right margins.</summary>
    public Unit ContentWidth => PageWidth - Margins.Horizontal;

    /// <summary>Usable height — page height minus the top and bottom margins.</summary>
    public Unit ContentHeight => PageHeight - Margins.Vertical;

    /// <summary>True for an endless roll (a thermal receipt), signalled by a paper height of zero. The
    /// sheet grows to fit the content.</summary>
    public bool IsContinuous => Paper.Height == Unit.Zero;
}
