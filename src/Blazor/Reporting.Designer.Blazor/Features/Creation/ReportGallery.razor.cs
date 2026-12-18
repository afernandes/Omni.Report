using Microsoft.AspNetCore.Components;
using Reporting.Authoring;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class ReportGallery
{
    [Inject] private IEnumerable<IReportTemplateProvider> Templates { get; set; } = [];
    [Inject] private IEnumerable<IReportWizard> Wizards { get; set; } = [];
    [Parameter] public EventCallback<CreationChoice> Selected { get; set; }
    [Parameter] public bool HasSources { get; set; }
    private string _query = "";
    private CreationChoice[] _choices = [];

    private readonly List<string> _errors = [];

    protected override void OnInitialized()
    {
        var accepted = new List<CreationChoice>();
        foreach (var group in CreationChoice.Catalog(Templates, Wizards).GroupBy(choice => choice.Id, StringComparer.OrdinalIgnoreCase))
        {
            var choice = group.First();
            if (group.Count() > 1)
            {
                _errors.Add(T("Duplicate template ID: {0}. Check the application registrations.", group.Key));
                if (choice.Model is not null || choice.Wizard is not null) continue;
            }
            if (string.IsNullOrWhiteSpace(choice.Id) || string.IsNullOrWhiteSpace(choice.Title)
                || string.IsNullOrWhiteSpace(choice.Category) || string.IsNullOrWhiteSpace(choice.Description)
                || ((choice.Model is not null || choice.Wizard is not null) && string.IsNullOrWhiteSpace(choice.Origin))
                || !Enum.IsDefined(choice.Thumbnail) || !Enum.IsDefined(choice.Kind)
                || (choice.Wizard is { } wizard && (wizard.Layout == ReportTemplate.Blank
                    || wizard.Options.Any(option => string.IsNullOrWhiteSpace(option.Key))
                    || wizard.Options.DistinctBy(option => option.Key, StringComparer.OrdinalIgnoreCase).Count() != wizard.Options.Count)))
            {
                _errors.Add(T("Invalid template registration: {0}.", choice.Title));
                continue;
            }
            accepted.Add(choice);
        }
        _choices = accepted.ToArray();
    }

    private string Title(CreationChoice choice) => T(choice.Title);

    private string Requirement(CreationChoice choice) => choice.Model is not null ? T("Ready to use")
        : choice.Wizard?.RequiresNumericField == true ? T("Numeric field required")
        : choice.Kind switch
        {
            ReportTemplate.Blank => T("No data required"),
            ReportTemplate.MasterDetail => T("Related sources"),
            _ => HasSources ? T("Data source") : T("Add a data source")
        };

    private bool Matches(CreationChoice choice) =>
        $"{choice.Id} {(choice.Origin is null ? "" : T(choice.Origin))} {Title(choice)} {T(choice.Category)} {T(choice.Description)} {Requirement(choice)}"
            .Contains(_query.Trim(), StringComparison.CurrentCultureIgnoreCase);
}
