namespace Reporting.Authoring;

/// <summary>Stable host identifier and localizable display keys. Thumbnails are built-in layouts, never markup.</summary>
public sealed record ReportTemplateDescriptor(string Id, string Title, string Category, string Description,
    string Origin, ReportTemplate Thumbnail = ReportTemplate.Blank);
