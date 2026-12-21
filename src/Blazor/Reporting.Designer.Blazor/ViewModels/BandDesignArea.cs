using Reporting.Geometry;
using Reporting.Paper;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>The editable cell in a flowing band. A missing area preserves ordinary band editing.</summary>
internal sealed record BandDesignArea(Unit Width, Unit Height)
{
    internal static BandDesignArea? For(PageSetup setup, BandViewModel band)
    {
        if (band.Kind is DesignerBandKind.PageHeader or DesignerBandKind.PageFooter or DesignerBandKind.ReportHeader)
        {
            return null;
        }

        var labels = band.Kind == DesignerBandKind.Detail ? setup.Labels : null;
        return labels is not null || (!setup.IsContinuous && setup.Columns > 1)
            ? new BandDesignArea(setup.GetColumnWidth(), labels?.Height ?? band.Height) : null;
    }

    internal static BandDesignArea? For(ReportDefinitionViewModel? report, ElementViewModel element)
    {
        if (element.ParentElement is { } container) return Local(container);
        if (report is null || (report.PageSetup.Labels is null && (report.PageSetup.Columns <= 1 || report.PageSetup.IsContinuous)))
        {
            return null;
        }
        var band = report.Bands.FirstOrDefault(b => b.Elements.Contains(element));
        return band is null ? null : For(report.PageSetup, band);
    }

    internal static BandDesignArea Local(ElementViewModel parent) => FromFrame(parent.Bounds, parent.Content.Angle);

    internal BandDesignArea Inside(ElementViewModel parent) =>
        FromFrame(parent.Bounds with
        {
            Width = FitWidth(parent.X, parent.Width),
            Height = FitHeight(parent.Y, parent.Height)
        }, parent.Content.Angle);

    private static BandDesignArea FromFrame(Rectangle bounds, double angle)
    {
        var local = new ContainerTransform(bounds, QuarterTurn.IsSupported(angle) ? angle : 0).LocalBounds;
        return new(local.Width, local.Height);
    }

    internal static void EditProperty(ReportDefinitionViewModel? report, ElementViewModel element, string property, Unit value, ElementViewModel? owner = null)
    {
        var area = For(report, owner ?? element);
        switch (property)
        {
            case nameof(element.X):
                element.X = area?.FitX(value, element.Width) ?? value;
                break;
            case nameof(element.Y):
                element.Y = area?.FitY(value, element.Height) ?? value;
                break;
            case nameof(element.Width):
                element.Width = area?.FitWidth(element.X, value) ?? value;
                break;
            case nameof(element.Height):
                element.Height = area?.FitHeight(element.Y, value) ?? value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(property));
        }
    }

    private static Unit Limit(Unit value, Unit edge, Unit occupied)
        => new((int)Math.Clamp(value.Mils, 0L, Math.Max(0L, (long)edge.Mils - occupied.Mils)));

    internal Unit FitX(Unit x, Unit width) => Limit(x, Width, width);
    internal Unit FitY(Unit y, Unit height) => Limit(y, Height, height);
    internal Unit FitWidth(Unit x, Unit width) => Limit(width, Width, x);
    internal Unit FitHeight(Unit y, Unit height) => Limit(height, Height, y);

    internal bool Contains(Rectangle bounds) => bounds.X >= Unit.Zero && bounds.Y >= Unit.Zero
        && bounds.Width >= Unit.Zero && bounds.Height >= Unit.Zero
        && (long)bounds.X.Mils + bounds.Width.Mils <= Width.Mils
        && (long)bounds.Y.Mils + bounds.Height.Mils <= Height.Mils;

    internal Rectangle Fit(Rectangle bounds)
    {
        var width = FitWidth(Unit.Zero, bounds.Width);
        var height = FitHeight(Unit.Zero, bounds.Height);
        return new Rectangle(FitX(bounds.X, width), FitY(bounds.Y, height), width, height);
    }
}
