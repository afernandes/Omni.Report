namespace Reporting.Designer.Blazor.Features.Creation;

/// <summary>Provides immutable starting documents from the host.</summary>
public interface IReportTemplateProvider
{
    IEnumerable<ReportDefinition> Templates { get; }
}
