using Reporting.Output;

namespace Reporting.Designer.Blazor.Services;

/// <summary>
/// Default implementation. Reads two sources from DI:
/// <list type="bullet">
/// <item>Every <see cref="ExporterDescriptor"/> the host registered explicitly. These
/// carry the host's preferred labels / icons / ordering.</item>
/// <item>Every <see cref="IReportExporter"/> the host registered without a wrapping
/// descriptor. Each one is auto-wrapped with defaults based on its <c>Format</c> string
/// so a host that just registers exporters gets sensible buttons out of the box.</item>
/// </list>
/// Duplicates (same <c>Format</c>) are de-duped — explicit descriptors win.
/// </summary>
public sealed class ExporterRegistry : IExporterRegistry
{
    private readonly List<ExporterDescriptor> _descriptors;
    private readonly Dictionary<string, ExporterDescriptor> _byFormat;

    public ExporterRegistry(
        IEnumerable<ExporterDescriptor> explicitDescriptors,
        IEnumerable<IReportExporter> rawExporters)
    {
        // Explicit descriptors come first — they're what the host customised.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _descriptors = new List<ExporterDescriptor>();
        foreach (var d in explicitDescriptors)
        {
            if (seen.Add(d.Format)) _descriptors.Add(d);
        }
        // Auto-wrap raw IReportExporter registrations the host didn't customise.
        foreach (var exp in rawExporters)
        {
            if (seen.Add(exp.Format)) _descriptors.Add(WrapWithDefaults(exp));
        }
        _descriptors.Sort((a, b) => a.Order.CompareTo(b.Order));
        _byFormat = _descriptors.ToDictionary(d => d.Format, d => d, StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public IReadOnlyList<ExporterDescriptor> Descriptors => _descriptors;

    /// <inheritdoc/>
    public ExporterDescriptor? Find(string format)
        => string.IsNullOrEmpty(format) ? null
           : _byFormat.TryGetValue(format, out var d) ? d : null;

    /// <summary>Generates a sensible label/icon/order for an exporter the host didn't
    /// describe explicitly. The mapping covers the built-in
    /// formats. Unknown formats get a generic <c>file</c> icon and the format name
    /// uppercased as label.</summary>
    private static ExporterDescriptor WrapWithDefaults(IReportExporter exporter)
    {
        ExporterDescriptor descriptor = exporter.Format.ToLowerInvariant() switch
        {
            "pdf" => new(exporter, "PDF", "Portable Document Format — preserves vectors and fonts", "file-pdf", Order: 10, IsPrimary: true),
            "xlsx" => new(exporter, "Excel", "Excel workbook (XLSX) with typed values and formatting", "file-spreadsheet", Order: 20),
            "docx" => new(exporter, "Word", "Editable Word document (DOCX)", "file-word", Order: 25),
            "html" => new(exporter, "HTML", "Static HTML page with vector SVG", "file-code", Order: 30),
            "svg" => new(exporter, "SVG", "Scalable vector graphics, one file per page", "vector-curve", Order: 40),
            "csv" => new(exporter, "CSV", "Comma-separated values", "file-csv", Order: 50),
            "json" => new(exporter, "JSON", "Structured JSON for API consumers", "braces", Order: 60),
            "markdown" => new(exporter, "Markdown", "Markdown for documentation, GitHub and wikis", "markdown", Order: 70),
            "xml" => new(exporter, "XML", "Export as XML", "list-tree", Order: 80),
            _ => new(exporter, exporter.Format.ToUpperInvariant(),
                             $"Export as {exporter.Format.ToUpperInvariant()}", "file", Order: 1000),
        };
        return descriptor with { UsesDefaultDescription = true };
    }
}
