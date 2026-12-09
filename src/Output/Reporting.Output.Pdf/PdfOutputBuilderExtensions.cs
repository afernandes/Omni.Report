using Reporting.Output;
using Reporting.Output.Pdf;

namespace Reporting.Hosting;

/// <summary>Fluent registration for the PDF output package.</summary>
public static class PdfOutputBuilderExtensions
{
    /// <summary>Registers the PDF exporter and its options, returning the original builder for chaining.</summary>
    public static TBuilder UsePdfOutput<TBuilder>(this TBuilder builder, PdfExportOptions? options = null)
        where TBuilder : class, IReportOutputBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        options ??= PdfExportOptions.Default;
        builder.RegisterOutput(new SkiaPdfExporter(options), options);
        return builder;
    }
}
