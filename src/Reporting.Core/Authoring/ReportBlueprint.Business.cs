using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Authoring;

public sealed partial record ReportBlueprint
{
    /// <summary>Shared branding and density for business templates.</summary>
    public ReportIdentity Identity { get; init; } = new();
    /// <summary>Optional plain text identifying the issuer.</summary>
    public string? Issuer { get; init; }
    /// <summary>Optional invoice reference.</summary>
    public string? Reference { get; init; }
    /// <summary>Optional customer identification.</summary>
    public string? Customer { get; init; }

    /// <summary>Apply a reusable identity to a business template.</summary>
    public ReportBlueprint WithIdentity(ReportIdentity identity) =>
        this with { Identity = identity ?? throw new ArgumentNullException(nameof(identity)) };

    /// <summary>Lay out fixed-size labels on the current paper.</summary>
    public ReportBlueprint WithLabels(LabelStock stock) =>
        this with { Template = ReportTemplate.Labels, Page = stock.Apply(Page) };

    /// <summary>Select a continuous 58 or 80 mm roll and uniform margins.</summary>
    public ReportBlueprint WithReceipt(int widthMm, double marginMm = 3)
    {
        if (widthMm is not (58 or 80)) throw new ArgumentOutOfRangeException(nameof(widthMm));
        if (!double.IsFinite(marginMm) || marginMm < 0 || 2 * marginMm >= widthMm)
            throw new ArgumentOutOfRangeException(nameof(marginMm));
        return this with
        {
            Template = ReportTemplate.Thermal,
            Page = new PageSetup(widthMm == 58 ? PaperSize.Thermal58 : PaperSize.Thermal80,
                Margins: Thickness.Uniform(Mm(marginMm)))
        };
    }

    /// <summary>Identify a commercial invoice. Values are printed as literal text.</summary>
    public ReportBlueprint WithInvoice(string? issuer, string? reference, string? customer) =>
        this with { Template = ReportTemplate.Invoice, Issuer = issuer, Reference = reference, Customer = customer };

    /// <summary>Use the selected master fields for identification and sum the related item amounts per master.</summary>
    public ReportBlueprint WithInvoiceItems(string relation, string amount, params BlueprintColumn[] items) =>
        WithItems(relation, items) with { Template = ReportTemplate.Invoice, Total = amount, Count = false };

    private bool IsBusinessDocument => Template is ReportTemplate.Labels or ReportTemplate.Invoice or ReportTemplate.Thermal;
    private bool IsLinkedInvoice => Template == ReportTemplate.Invoice && ChildColumns is not null;
    private bool HasLogo => Identity.Logo.Count > 0;
    private Unit LabelContentHeight(int count) => Mm(count * (Identity.Compact ? 4.5 : 5) + (HasLogo ? 9 : 0));
    private static Style BusinessStyle(string name) => new(BasedOn: name);
    private IEnumerable<string> Identification => new[] { Issuer, Reference, Customer }.OfType<string>()
        .Where(line => !string.IsNullOrWhiteSpace(line));

    private void ValidateBusinessDocument(List<BlueprintIssue> issues, PageSetup page, Dictionary<string, BlueprintField> catalog)
    {
        var margins = page.Margins;
        if (margins.Left < Unit.Zero || margins.Top < Unit.Zero || margins.Right < Unit.Zero || margins.Bottom < Unit.Zero ||
            page.GetColumnWidth() < Mm(10) || Template != ReportTemplate.Thermal && page.IsContinuous)
        {
            issues.Add(new("business.bounds", nameof(Page), "Check margins and printable width."));
        }
        if (Template == ReportTemplate.Thermal && (page.Paper != PaperSize.Thermal58 && page.Paper != PaperSize.Thermal80 ||
            page.Orientation != Orientation.Portrait || page.Columns != 1 || page.Labels is not null))
        {
            issues.Add(new("receipt.paper", nameof(Page), "Select a 58 or 80 mm continuous roll."));
        }
        if (!Enum.IsDefined(Identity.Presentation) || string.IsNullOrWhiteSpace(Identity.FontFamily))
            issues.Add(new("identity.font", nameof(Identity), "Choose a font and presentation."));
        if (Identity.Logo.Count > 4 * 1024 * 1024)
            issues.Add(new("identity.logo", nameof(Identity), "The logo must be at most 4 MB."));
        if (Template != ReportTemplate.Invoice) return;
        if (Count || CountRows) issues.Add(new("invoice.sum", nameof(Columns), "Invoice totals require a sum."));
        if (Columns.Count > 0 && !Columns.Select(c => c.Field).SequenceEqual(Fields ?? []))
            issues.Add(new("columns.mismatch", nameof(Columns), "Review the selected fields and their order."));
        CheckColumns(Columns, catalog, page.GetColumnWidth(), nameof(Columns), issues);
        if (page.ContentHeight < HeaderHeight + Mm(Identity.LineMm * (IsLinkedInvoice ? (Fields?.Count ?? 0) + 2 : 2) + 9))
            issues.Add(new("invoice.height", nameof(Page), "The invoice header and items do not fit on the page."));
    }

    private Unit HeaderHeight => Mm((HasLogo ? 15 : Identity.Compact ? 7 : 10) + Identification.Count() * Identity.LineMm + 2);

    private ImageElement Logo(Unit size) => new()
    {
        Source = ImageSourceKind.Inline,
        InlineData = Identity.Logo,
        Sizing = ImageSizing.Fit,
        Bounds = new(Unit.Zero, Unit.Zero, size, size)
    };

    private ReportBand BusinessHeader(Unit width)
    {
        var elements = new List<ReportElement>();
        var logoWidth = HasLogo ? Mm(Math.Min(14, width.ToMm() / 3)) : Unit.Zero;
        if (HasLogo) elements.Add(Logo(logoWidth));
        var y = Mm(HasLogo ? 15 : Identity.Compact ? 7 : 10);
        elements.Add(new LabelElement
        {
            Text = Name.Trim(),
            Style = BusinessStyle("Heading"),
            Bounds = new(logoWidth, Unit.Zero, width - logoWidth, y)
        });
        var line = Mm(Identity.LineMm);
        foreach (var text in Identification)
        {
            elements.Add(new LabelElement { Text = text, Style = BusinessStyle("Body"), Bounds = new(Unit.Zero, y, width, line) });
            y += line;
        }
        return new(BandKind.ReportHeader, HeaderHeight, new(elements));
    }

    private ReportBand BusinessTotal(BandKind kind, Unit width, bool related = false)
    {
        var expression = $"{(Count ? "Count" : "Sum")}({Field(Total!)}{(related ? ", 'Items'" : "")})";
        var format = Count ? "" : Template == ReportTemplate.Invoice ? ":C2" : ":N2";
        return new(kind, Mm(9), new([new TextBoxElement
        {
            Expression = $"Total: {{{expression}{format}}}", Bounds = new(Unit.Zero, Unit.Zero, width, Mm(8)),
            Style = BusinessStyle("Total")
        }]));
    }

    private ReportDefinition BuildBusinessDocument(ReportDefinition report, DataSourceDefinition source,
        DetailBand detail, string[] fields, Dictionary<string, string> captions, Unit width)
    {
        report = report with { NamedStyles = Identity.Styles(Accent) };
        var line = Mm(Identity.LineMm);
        if (Template == ReportTemplate.Labels)
        {
            var elements = new List<ReportElement>();
            if (HasLogo) elements.Add(Logo(Mm(8)));
            for (int i = 0; i < fields.Length; i++)
            {
                elements.Add(new TextBoxElement
                {
                    Bounds = new(Unit.Zero, LabelContentHeight(i), width, LabelContentHeight(i + 1) - LabelContentHeight(i)),
                    Expression = Token(fields[i]),
                    Style = BusinessStyle(i == 0 ? "Heading" : "Body")
                });
            }
            return report with { Detail = detail with { Height = report.PageSetup.Labels!.Height, Elements = new(elements) } };
        }
        report = report with { ReportHeader = BusinessHeader(width) };
        if (Template == ReportTemplate.Thermal || IsLinkedInvoice)
        {
            detail = detail with
            {
                Height = new Unit(fields.Length * line.Mils),
                CanGrow = true,
                Elements = new(fields.Select((field, index) => (ReportElement)new TextBoxElement
                {
                    Expression = captions[field] + ": " + Token(field),
                    CanGrow = true,
                    Style = BusinessStyle("Body"),
                    Bounds = new(Unit.Zero, new Unit(index * line.Mils), width, line)
                }))
            };
        }
        if (IsLinkedInvoice)
        {
            var link = source.Relations.Single(r => r.Name == Relation && r.ParentSource == source.Name);
            var child = report.DataSources.Single(d => d.Name == link.ChildSource);
            var titles = BlueprintField.From(child).ToDictionary(f => f.Name, f => f.Caption);
            var items = ChildColumns!;
            var sub = new SubDetailBand("Items", link.Name, line, ListRow(items, width, false, titles),
                Header: new(BandKind.GroupHeader, line, ListRow(items, width, true, titles)),
                Footer: BusinessTotal(BandKind.GroupFooter, width, true), PrintIfEmpty: true);
            return report with { Detail = detail with { SubDetails = new([sub]) } };
        }
        if (Template == ReportTemplate.Invoice)
        {
            var items = Columns.Count > 0 ? Columns : fields.Select(field => new BlueprintColumn(field)).ToArray();
            detail = detail with { Height = line, CanGrow = true, Elements = ListRow(items, width, false, captions) };
            report = report with { PageHeader = new(BandKind.PageHeader, line, ListRow(items, width, true, captions)) };
        }
        return report with { Detail = detail, ReportFooter = Total is null ? null : BusinessTotal(BandKind.ReportFooter, width) };
    }
}
