using Reporting.Authoring;

namespace Reporting.Designer.Blazor.Features.Creation;

/// <summary>Creates a specialized report from the user's field selection and page options.</summary>
public interface IReportWizard
{
    string Title { get; }
    ReportDefinition Create(ReportBlueprint blueprint, ReportDefinition schema);
}
