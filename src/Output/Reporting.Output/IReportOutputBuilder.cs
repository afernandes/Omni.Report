namespace Reporting.Output;

/// <summary>Lets individual output packages configure a host without referencing a particular hosting framework.</summary>
public interface IReportOutputBuilder
{
    /// <summary>Registers the exporter and the options used to construct it.</summary>
    void RegisterOutput<TOptions>(IReportExporter exporter, TOptions options) where TOptions : class;
}
