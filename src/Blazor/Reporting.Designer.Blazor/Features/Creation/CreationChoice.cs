using Reporting.Authoring;

namespace Reporting.Designer.Blazor.Features.Creation;

public sealed record CreationChoice(ReportTemplate Kind, string Category, string Title, string Description,
    ReportStarter? Model = null, IReportWizard? Wizard = null)
{
    private ReportTemplateDescriptor? Descriptor => Model?.Descriptor ?? Wizard?.Descriptor;
    public string Id => Descriptor?.Id ?? $"builtin.{Kind}";
    public string? Origin => Descriptor?.Origin;
    public ReportTemplate Thumbnail => Descriptor?.Thumbnail ?? Kind;

    public static IEnumerable<CreationChoice> Catalog(IEnumerable<IReportTemplateProvider> providers,
        IEnumerable<IReportWizard> wizards)
    {
        yield return new(ReportTemplate.Blank, "Start from scratch", "Blank", "Choose paper and start drawing.");
        yield return new(ReportTemplate.Tabular, "Create with data", "Tabular", "List records in columns.");
        yield return new(ReportTemplate.Grouped, "Create with data", "Grouped", "Organize rows by a field and add totals.");
        yield return new(ReportTemplate.Matrix, "Create with data", "Matrix", "Compare a measure across two dimensions.");
        yield return new(ReportTemplate.MasterDetail, "Create with data", "Master and detail", "Show related records under each parent.");
        yield return new(ReportTemplate.Labels, "Business documents", "Labels", "Arrange records on a sheet of labels.");
        yield return new(ReportTemplate.Thermal, "Business documents", "Thermal receipt", "Print a continuous 58 or 80 mm receipt.");
        yield return new(ReportTemplate.Invoice, "Business documents", "Invoice", "List items with a heading and total.");
        foreach (var model in providers.SelectMany(provider => provider.Templates))
        {
            var info = model.Descriptor;
            yield return new(ReportTemplate.Blank, info.Category, info.Title, info.Description, Model: model);
        }
        foreach (var wizard in wizards)
        {
            var info = wizard.Descriptor;
            yield return new(wizard.Layout, info.Category, info.Title, info.Description, Wizard: wizard);
        }
    }
}
