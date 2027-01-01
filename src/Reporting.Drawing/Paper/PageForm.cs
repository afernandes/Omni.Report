using Reporting.Common;
using Reporting.Geometry;
using System.Text.Json.Serialization;

namespace Reporting.Paper;

/// <summary>Physical sheet artwork, independent of the report watermark and content flow.</summary>
public sealed record PageForm(
    [property: JsonConverter(typeof(EmbeddedBytesJsonConverter))] EquatableArray<byte> Data)
{
    /// <summary>Opacity of the editing guide only.</summary>
    public double GuideOpacity { get; init; } = 0.35;

    /// <summary>Optional page-scoped bindings resolved before recording.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PageFormExpressions? Expressions { get; init; }

    /// <summary>Operations that include this image.</summary>
    public PageFormDestination Destinations { get; init; }
    /// <summary>Target area on the physical sheet.</summary>
    public PageFormArea Area { get; init; }
    /// <summary>Manual left offset.</summary>
    public Unit X { get; init; }
    /// <summary>Manual top offset.</summary>
    public Unit Y { get; init; }
    /// <summary>Manual width.</summary>
    public Unit Width { get; init; }
    /// <summary>Manual height.</summary>
    public Unit Height { get; init; }
    /// <summary>Fit and center instead of stretching.</summary>
    public bool PreserveAspectRatio { get; init; } = true;

    /// <summary>Resolves a single operation without modifying the document.</summary>
    public bool Includes(PageFormDestination destination, PaperMode paper = PaperMode.UseDocumentSettings,
        bool allowed = true)
    {
        if (destination is not (PageFormDestination.Preview or PageFormDestination.Export or PageFormDestination.Print))
            throw new ArgumentOutOfRangeException(nameof(destination));
        if (!Enum.IsDefined(paper) || (destination != PageFormDestination.Print && paper != PaperMode.UseDocumentSettings))
            throw new ArgumentOutOfRangeException(nameof(paper));
        if (!allowed || Destinations == PageFormDestination.DesignOnly || (Destinations & ~PageFormDestination.All) != 0)
            return false;
        return paper switch
        {
            PaperMode.PlainPaper => true,
            PaperMode.PreprintedPaper => false,
            _ => (Destinations & destination) != 0
        };
    }

    /// <summary>Returns the target rectangle in oriented sheet coordinates.</summary>
    public Rectangle GetBounds(PhysicalPageSetup page)
    {
        var bounds = Area switch
        {
            PageFormArea.Page => new Rectangle(default, default, page.PageWidth, page.PageHeight),
            PageFormArea.Content => new Rectangle(page.Margins.Left, page.Margins.Top, page.ContentWidth, page.ContentHeight),
            PageFormArea.Manual => new Rectangle(X, Y, Width, Height),
            _ => throw new InvalidDataException("Unknown page form area.")
        };
        if (page.IsContinuous || bounds.Width.Mils <= 0 || bounds.Height.Mils <= 0 ||
            bounds.X.Mils < 0 || bounds.Y.Mils < 0 ||
            (long)bounds.X.Mils + bounds.Width.Mils > page.PageWidth.Mils ||
            (long)bounds.Y.Mils + bounds.Height.Mils > page.PageHeight.Mils)
        {
            throw new InvalidDataException("Page forms require a positive area within a fixed sheet.");
        }
        return bounds;
    }

    /// <summary>Checks image metadata, destination flags and physical placement.</summary>
    public void Validate(PhysicalPageSetup page) => Validate(page, 40_000_000);

    internal void Validate(PhysicalPageSetup page, int maxPixels)
    {
        if (GuideOpacity is not (>= 0 and <= 1))
            throw new InvalidDataException("Invalid guide opacity.");
        _ = GetBounds(page);
        if ((Destinations & ~PageFormDestination.All) != 0)
            throw new InvalidDataException("Invalid page form destinations.");
        PageFormImage.Validate(Data.AsSpan(), maxPixels);
    }
}
