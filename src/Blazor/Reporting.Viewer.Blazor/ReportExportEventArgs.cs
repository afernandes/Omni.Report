namespace Reporting.Viewer.Blazor;

/// <summary>Arguments raised by <see cref="ReportViewer.OnExported"/>.</summary>
public sealed record ReportExportEventArgs(string Extension, string FileName, byte[] Bytes)
{
    /// <summary>Whether the browser accepted the download request.</summary>
    public bool BrowserDownloadStarted { get; init; } = true;

    /// <summary>Set after delivering the bytes through a host-provided fallback.</summary>
    public bool HandledByHost { get; set; }
}
