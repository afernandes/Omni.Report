using Reporting.Output;
using Reporting.Output.Docx;

namespace Reporting.Hosting;

/// <summary>Fluent registration for the DOCX output package.</summary>
public static class DocxOutputBuilderExtensions
{
    /// <summary>Registers the DOCX exporter and its options, returning the original builder for chaining.</summary>
    public static TBuilder UseDocxOutput<TBuilder>(this TBuilder builder, DocxExportOptions? options = null)
        where TBuilder : class, IReportOutputBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        options ??= DocxExportOptions.Default;
        builder.RegisterOutput(new DocxExporter(options), options);
        return builder;
    }
}
