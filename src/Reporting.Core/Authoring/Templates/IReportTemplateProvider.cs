namespace Reporting.Authoring;

/// <summary>Provides ready layouts without running queries during discovery.</summary>
public interface IReportTemplateProvider
{
    /// <summary>Descriptors and factories for the host's layouts.</summary>
    IEnumerable<ReportStarter> Templates { get; }
}
