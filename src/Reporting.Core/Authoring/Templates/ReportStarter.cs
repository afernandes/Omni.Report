namespace Reporting.Authoring;

/// <summary>A ready layout. The host creates an independent editable definition only when picked.</summary>
public sealed record ReportStarter(ReportTemplateDescriptor Descriptor, Func<ReportDefinition> Create);
