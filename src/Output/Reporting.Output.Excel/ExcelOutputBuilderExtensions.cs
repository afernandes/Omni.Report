using Reporting.Output;
using Reporting.Output.Excel;

namespace Reporting.Hosting;

/// <summary>Fluent registration for the EXCEL output package.</summary>
public static class ExcelOutputBuilderExtensions
{
    /// <summary>Registers the EXCEL exporter and its options, returning the original builder for chaining.</summary>
    public static TBuilder UseExcelOutput<TBuilder>(this TBuilder builder, ExcelExportOptions? options = null)
        where TBuilder : class, IReportOutputBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        options ??= ExcelExportOptions.Default;
        builder.RegisterOutput(new ExcelExporter(options), options);
        return builder;
    }
}
