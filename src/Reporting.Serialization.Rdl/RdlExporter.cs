using System.Text;
using System.Xml;
using Reporting.Serialization.Internal;

namespace Reporting.Serialization;

/// <summary>
/// Serialises a <see cref="ReportDefinition"/> to an SSRS <c>.rdl</c> file (the
/// <c>…/2016/01/reportdefinition</c> namespace SSRS and Report Builder read) — the inverse of
/// <see cref="RdlImporter"/>. Together they enable the native <c>.rdl → import → edit → export → .rdl</c>
/// cycle (previously OmniReport could read <c>.rdl</c> but only save its own <c>.repx</c>/<c>.repjson</c>).
/// <para>As an <see cref="IReportSerializer"/>, <see cref="Load"/> delegates to <see cref="RdlImporter"/>, so
/// <c>Load(Save(def))</c> is the round-trip contract. Areas that don't map cleanly to RDL are recorded in
/// <c>Metadata["ExportWarnings"]</c> (mirroring the importer's <c>ImportWarnings</c> policy — never a silent
/// drop). This is layered in phases: PR1 = page skeleton; report items, datasets, parameters and Tablix
/// follow.</para>
/// </summary>
public sealed class RdlExporter : IReportSerializer
{
    public string Format => "rdl";
    public string FileExtension => ".rdl";

    /// <summary>Reject migration warnings on load and before writing on save.</summary>
    public bool StrictMode { get; init; }

    /// <summary>Aspects of the last <see cref="Save"/> that don't yet map to RDL (data regions, embedded
    /// images, unsupported items) — mirrors the importer's <c>ImportWarnings</c> so loss is never silent.
    /// Reset on each <see cref="Save"/> call.</summary>
    public IReadOnlyList<string> Warnings { get; private set; } = [];

    public void Save(ReportDefinition definition, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stream);
        var warnings = new List<string>();
        if (definition.Metadata.TryGetValue("ImportWarnings", out var previous)
            && !string.IsNullOrWhiteSpace(previous))
        {
            warnings.Add($"Unresolved import warnings: {previous}");
        }
        if (!string.IsNullOrWhiteSpace(definition.Detail.FilterExpression)
            || definition.Detail.SubDetails.Any(s => !string.IsNullOrWhiteSpace(s.FilterExpression)))
        {
            warnings.Add("RDL_FILTER_SCOPE: Detail and sub-detail filters cannot be exported to RDL.");
        }
        if (definition.Extensions.Count > 0)
        {
            warnings.Add("RDL_EXTENSIONS: Report-level extensions cannot be exported to RDL.");
        }
        RdlStyleDiagnostics.Check(definition, warnings);
        if (definition.PageSetup.Form is not null)
            warnings.Add("RDL_PAGE_FORM: Physical page forms and their output destinations cannot be represented by this RDL exporter.");
        if (definition.PageSetup.Watermark is not null || definition.Watermarks is not null)
            warnings.Add("RDL_WATERMARK: Page watermarks cannot be represented by this RDL exporter.");
        if (definition.PageSetup.Labels is { } labels)
        {
            warnings.Add("RDL_LABEL_LAYOUT: Fixed label height and row spacing are exported as a detail band height.");
            definition = definition with { Detail = definition.Detail with { Height = labels.Height + labels.RowSpacing } };
        }
        var document = RdlWriter.Write(definition, warnings);
        Warnings = warnings;
        if (StrictMode && warnings.Count > 0) throw new RdlMigrationException(warnings);
        var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
        using var writer = XmlWriter.Create(stream, settings);
        document.Save(writer);
    }

    /// <summary>Reads an <c>.rdl</c> back into a <see cref="ReportDefinition"/> via <see cref="RdlImporter"/>
    /// — so a single <see cref="RdlExporter"/> instance is a full RDL serializer.</summary>
    public ReportDefinition Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return new RdlImporter { StrictMode = StrictMode }.Import(stream);
    }
}
