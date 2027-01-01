using Reporting.Common;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Paper;

namespace Reporting.Layout;

/// <summary>One physical page of a rendered report — a flat list of positioned primitives.</summary>
public sealed record RenderedPage(
    int PageNumber,
    PhysicalPageSetup PageSetup,
    EquatableArray<LayoutPrimitive> Primitives)
{
    /// <summary>Whether this page contains output artwork.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasPageForm => PageSetup.Form is { Destinations: not PageFormDestination.DesignOnly };

    /// <summary>Projects this page for one output operation, sharing all content primitives.</summary>
    public RenderedPage ForPaper(PaperMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (mode == PaperMode.UseDocumentSettings || PageSetup.Form is not { } form) return this;
        var artwork = form.Includes(PageFormDestination.Print, mode)
            ? form with { Destinations = PageFormDestination.All }
            : null;
        return this with { PageSetup = PageSetup with { Form = artwork } };
    }

    /// <summary>Resolves roll paper for output without changing the recorded definition.
    /// The minimum frame reserves one point below the top margin, even on an empty page.</summary>
    public PhysicalPageSetup ResolvePageSetup()
    {
        if (!PageSetup.IsContinuous)
        {
            return PageSetup;
        }

        long bottom = 0;
        foreach (var primitive in Primitives)
        {
            var bounds = primitive.Bounds;
            bottom = Math.Max(bottom, (long)bounds.Y.Mils + bounds.Height.Mils);
        }

        long minimum = Math.Max(0, PageSetup.Margins.Top.Mils) + (long)Unit.FromPoint(1).Mils;
        long height = Math.Max(minimum, bottom + PageSetup.Margins.Bottom.Mils);
        if (height > int.MaxValue)
        {
            throw new InvalidOperationException("The recorded page exceeds the supported height.");
        }

        return PageSetup with { Paper = PageSetup.Paper with { Height = new Unit((int)height) } };
    }
}
