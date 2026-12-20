using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Printing;
namespace Reporting.Designer.Blazor.Components;

public partial class BandPropertiesDialog
{
    [Parameter] public EventCallback<BandViewModel> OnRules { get; set; }
    [Parameter] public bool Visible { get; set; }
    [Parameter] public bool UsesLabelLayout { get; set; }
    [Parameter] public BandViewModel? Band { get; set; }
    [Parameter] public IEnumerable<string> DataSetNames { get; set; } = [];
    private readonly string _detailSourceId = $"detail-source-{Guid.NewGuid():N}";
    [Parameter] public EventCallback<string> OnEditExpression { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>True when the band is a region that consumes rows — Detail and SubDetail.
    /// Drives visibility of NoRowsMessage / Filter / Sort. Group bands also see Filter / Sort
    /// but NOT NoRowsMessage (RDL ties the "no rows" message to a data region, not a group).</summary>
    private bool IsDataRegion => Band?.Kind is DesignerBandKind.Detail or DesignerBandKind.SubDetail;

    private static readonly string[] AppearanceProperties = [nameof(IBand.Visible), nameof(DetailBand.BackgroundColor)];

    private bool IsGroup => Band?.Kind is DesignerBandKind.GroupHeader;

    private void SetDetailHeight(double millimeters)
    {
        if (Band is not null && double.IsFinite(millimeters) && millimeters >= 0
            && millimeters <= new Unit(int.MaxValue).ToMm())
        {
            Band.Height = Unit.FromMm(millimeters);
        }
    }

    private string DialogTitle => Band?.Kind switch
    {
        DesignerBandKind.Detail => T("Properties · Detail"),
        DesignerBandKind.SubDetail => T("Properties · Sub-detail · {0}", Band.DataMember ?? "?"),
        DesignerBandKind.GroupHeader => T("Properties · Group · {0}", Band.GroupName ?? "?"),
        DesignerBandKind.GroupFooter => T("Properties · Group footer"),
        DesignerBandKind.ReportHeader => T("Properties · Report header"),
        DesignerBandKind.PageHeader => T("Properties · Page header"),
        DesignerBandKind.PageFooter => T("Properties · Page footer"),
        DesignerBandKind.ReportFooter => T("Properties · Report footer"),
        _ => T("Band properties"),
    };

    private string PageBreakHint => Band?.PageBreak switch
    {
        PageBreak.Start => T("Start a new page before this band."),
        PageBreak.End => T("Start a new page after this band."),
        PageBreak.StartAndEnd => T("Print the band on its own page."),
        PageBreak.Between => T("Start a new page between group instances."),
        _ => T("Continue on the current page."),
    };

    private static PageBreak ParsePageBreak(string? raw)
        => string.IsNullOrEmpty(raw) ? PageBreak.None : Enum.Parse<PageBreak>(raw);

    private static string? AsNullable(string? v) => string.IsNullOrWhiteSpace(v) ? null : v;

    private void AddSort()
    {
        Band?.SortExpressions.Add(new SortDescriptorRule { Expression = "Fields." });
    }

    private void AddVariable()
    {
        Band?.Variables.Add(new GroupVariableRule { Name = "Var", Expression = "" });
    }

    private Task OnClosed() => OnClose.InvokeAsync();
}
