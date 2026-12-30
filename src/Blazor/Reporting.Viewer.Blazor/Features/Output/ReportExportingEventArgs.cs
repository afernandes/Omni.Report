using Reporting.Output;

namespace Reporting.Viewer.Blazor;

/// <summary>One pending download. FileName is independent of the document metadata.</summary>
public class ReportExportingEventArgs
{
    internal ReportExportingEventArgs(string documentName, string format, string fileName,
        int pageCount, PageRange? selection, CancellationToken cancellationToken)
    {
        DocumentName = documentName;
        Format = format;
        FileName = fileName;
        PageCount = pageCount;
        Selection = selection;
        CancellationToken = cancellationToken;
    }

    public string DocumentName { get; }
    public string Format { get; }
    public string FileName { get; set; }
    public int PageCount { get; }
    public PageRange? Selection { get; }
    public CancellationToken CancellationToken { get; }
    public bool Cancel { get; set; }
}
