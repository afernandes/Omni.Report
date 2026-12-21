using Reporting.Components;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Features.Creation;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private void OnInsert(DesignerElementKind kind) =>
        InsertFromToolbox(NewElement(kind, Unit.FromMm(15), Unit.FromMm(2)));

    private void OnInsertComponent(ReportComponentRegistration component) =>
        InsertFromToolbox(DesignerElementFactory.Create(component, Unit.FromMm(15), Unit.FromMm(2)));

    private ElementViewModel NewElement(DesignerElementKind kind, Unit x, Unit y) =>
        DesignerElementFactory.Create(kind, x, y, _resources?.FontOptions.DefaultFont);

    private void InsertFromToolbox(ElementViewModel element)
    {
        _drawer = null;
        var band = State.ActiveBand
            ?? State.Report.FindBand(DesignerBandKind.Detail)
            ?? State.Report.Bands.First();
        InsertElement(band, element, activateBand: false);
    }

    private void InsertElement(BandViewModel band, ElementViewModel element, bool activateBand)
    {
        if (State.EditingGroup is { } parent)
        {
            if (band != State.ActiveBand || !Features.Groups.GroupEdit.CanEnter(parent)) return;
            var bounds = BandDesignArea.Local(parent).Fit(element.Bounds);
            State.History.Push(new Features.Groups.PlaceElementCommand(band, parent, element,
                int.MaxValue, bounds, element.Content.Angle));
            State.SelectedElement = element;
            return;
        }
        FitElementInBand(band, element);
        State.History.Push(new AddElementCommand(band, element));
        State.SelectedElement = element;
        if (activateBand)
        {
            State.ActiveBand = band;
        }
    }

    /// <summary>Constrain placement to the design cell or make room in a flow band.</summary>
    private void FitElementInBand(BandViewModel band, ElementViewModel element)
    {
        if (BandDesignArea.For(State.Report.PageSetup, band) is { } area)
        {
            element.Bounds = area.Fit(element.Bounds);
            return;
        }
        var bandHmm = band.Height.ToMm();
        var elHmm = element.Height.ToMm();
        var elYmm = element.Y.ToMm();
        if (elYmm < 0)
        {
            elYmm = 0;
            element.Y = Unit.Zero;
        }
        if (elYmm + elHmm <= bandHmm)
        {
            return;
        }
        if (elHmm <= bandHmm)
        {
            // Slide the element up so it fits within the band's current height.
            element.Y = Unit.FromMm(bandHmm - elHmm);
        }
        else
        {
            // Element is taller than the band itself — grow the band to accommodate.
            element.Y = Unit.Zero;
            band.Height = Unit.FromMm(elHmm);
        }
    }

    /// <summary>Insert a system field in the active band, falling back to the page footer.</summary>
    private void OnAddSystemField(ElementToolbox.SystemFieldDescriptor sf)
    {
        var band = State.ActiveBand
            ?? State.Report.FindBand(DesignerBandKind.PageFooter)
            ?? State.Report.FindBand(DesignerBandKind.Detail)
            ?? State.Report.Bands.First();
        var el = NewElement(DesignerElementKind.TextBox, Unit.FromMm(15), Unit.FromMm(2));
        el.Width = Unit.FromMm(Math.Max(20, sf.WidthMm));
        el.Expression = sf.Expression;
        el.Name = SanitizeName(sf.Label);
        InsertElement(band, el, activateBand: true);
    }

    private static string SanitizeName(string label)
    {
        var sb = new System.Text.StringBuilder(label.Length);
        foreach (var c in label)
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
            }
        }
        return sb.Length > 0 ? sb.ToString() : "Field";
    }
}
