namespace Reporting.Viewer.Blazor;

/// <summary>A host-owned value. The reader may inspect it when requested, but cannot edit it.</summary>
public sealed record FixedReportParameter(object? Value, bool ShowInDialog = false);
