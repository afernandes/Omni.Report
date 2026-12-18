using Reporting.Authoring;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Creation;

public sealed class WizardBusinessOptions
{
    public string Family { get; set; } = "Arial";
    public ReportPresentation Presentation { get; set; } = ReportPresentation.Corporate;
    public byte[] Logo { get; set; } = [];
    public bool Uploading { get; set; }
    public string? Issuer { get; set; }
    public string? Reference { get; set; }
    public string? Customer { get; set; }
    public int Roll { get; set; } = 80;
    public double RollMargin { get; set; } = 3;
    public int Columns { get; set; } = 2;
    public double Height { get; set; } = 36;
    public double ColumnGap { get; set; } = 3;
    public double RowGap { get; set; } = 2;
    public double Left { get; set; } = 10;
    public double Right { get; set; } = 10;
    public double Top { get; set; } = 10;
    public double Bottom { get; set; } = 10;
    public string? ItemAmount { get; set; }
    public bool ConfirmAmount { get; set; }

    public void Select(LabelStock stock)
    {
        Columns = stock.Columns;
        Height = Math.Round(stock.Height.ToMm(), 1);
        ColumnGap = Math.Round(stock.ColumnGap.ToMm(), 1);
        RowGap = Math.Round(stock.RowGap.ToMm(), 1);
        Left = Math.Round(stock.Margins.Left.ToMm(), 1);
        Right = Math.Round(stock.Margins.Right.ToMm(), 1);
        Top = Math.Round(stock.Margins.Top.ToMm(), 1);
        Bottom = Math.Round(stock.Margins.Bottom.ToMm(), 1);
    }

    private static Unit Mm(double value) => Unit.FromMm(Math.Clamp(value, -1000, 1000));

    public LabelStock Stock => new(Columns, Mm(Height), Mm(ColumnGap), Mm(RowGap),
        new Thickness(Mm(Left), Mm(Top), Mm(Right), Mm(Bottom)));

    public PageSetup Receipt => new(Roll == 58 ? PaperSize.Thermal58 : PaperSize.Thermal80,
        Margins: Thickness.Uniform(Mm(RollMargin)));

    internal ReportBlueprint Apply(ReportBlueprint plan, WizardListOptions list, WizardDataSelection data)
    {
        var result = plan.WithIdentity(new ReportIdentity(Family, plan.Accent, Presentation, new(Logo)));
        if (plan.Template == ReportTemplate.Labels) return result.WithLabels(Stock);
        if (plan.Template == ReportTemplate.Thermal) return result with { Page = Receipt, Issuer = Issuer };
        var invoice = result.WithInvoice(Issuer, Reference, Customer) with { Count = false };
        if (!string.IsNullOrWhiteSpace(data.Relation))
        {
            var items = list.ChildFields.Where(f => list.Items.ContainsKey(f.Name)).Select(f => list.Items[f.Name]);
            return invoice.WithInvoiceItems(data.Relation, ItemAmount ?? "", items.ToArray()) with { ConfirmNumeric = ConfirmAmount };
        }
        return invoice.WithColumns(data.OrderedFields.Select(name =>
            list.Master.GetValueOrDefault(name) ?? new BlueprintColumn(name)).ToArray());
    }
}
