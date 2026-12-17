namespace Reporting.Viewer.Blazor;

/// <summary>The viewer owns the stream. Read it during the callback without closing or retaining it.</summary>
public sealed record ReportExportStreamEventArgs(string Extension, string FileName, string ContentType,
    Stream Content, CancellationToken CancellationToken)
{
    /// <summary>Suppresses both browser delivery and the byte-array fallback when the host handled this export.</summary>
    public bool HandledByHost { get; set; }
}
