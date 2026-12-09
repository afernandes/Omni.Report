using Microsoft.Extensions.DependencyInjection;

namespace Reporting.Output;

/// <summary>Registers the first-party exporters in a host's container.</summary>
public static class OutputServiceCollectionExtensions
{
    /// <summary>
    /// Registers the nine first-party exporters (PDF, XLSX, DOCX, HTML, SVG, CSV, JSON, XML, Markdown) as
    /// <see cref="IReportExporter"/> singletons. The Designer's exporter registry discovers all registered formats;
    /// the Viewer's XLSX button uses the registered Excel exporter.
    /// </summary>
    /// <remarks>
    /// <para>For a host that needs only some formats, skip this package and register the exporters from the
    /// individual <c>Output.*</c> packages, for example <c>services.AddSingleton&lt;IReportExporter, SkiaPdfExporter&gt;()</c>;
    /// then ClosedXML (XLSX) and OpenXml (DOCX) are not restored at all.</para>
    /// </remarks>
    public static IServiceCollection AddOmniReportExporters(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        AddDefault(services, new Pdf.SkiaPdfExporter());
        AddDefault(services, new Excel.ExcelExporter());
        AddDefault(services, new Docx.DocxExporter());
        AddDefault(services, new Html.SvgHtmlExporter());
        AddDefault(services, new Svg.SvgExporter());
        AddDefault(services, new Csv.CsvExporter());
        AddDefault(services, new Json.JsonExporter());
        AddDefault(services, new Xml.XmlExporter());
        AddDefault(services, new Markdown.MarkdownExporter());
        return services;
    }

    private static void AddDefault(IServiceCollection services, IReportExporter exporter)
    {
        if (!services.Any(d => d.ServiceType == typeof(IReportExporter) && !d.IsKeyedService
            && d.ImplementationInstance is IReportExporter registered
            && string.Equals(registered.Format, exporter.Format, StringComparison.OrdinalIgnoreCase)))
        {
            services.AddSingleton(exporter);
        }
    }
}
