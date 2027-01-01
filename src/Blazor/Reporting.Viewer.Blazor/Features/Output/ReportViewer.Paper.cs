using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Printing;

namespace Reporting.Viewer.Blazor;

public partial class ReportViewer
{
    private RenderedPage? _paperPage;
    private bool _paperPrinting;
    private PaperMode _initialPaper;

    private Task ExportPdfAsync() => ChoosePaperAsync(false);
    private Task PrintAsync() => ChoosePaperAsync(true);

    private Task ChoosePaperAsync(bool printing)
    {
        if (PageCount == 0 || InteractionBusy || InvalidOutputRange || _paperPage is not null)
            return Task.CompletedTask;

        _paperPrinting = printing;
        _initialPaper = printing ? PrintOptions?.PaperMode ?? PaperMode.UseDocumentSettings
            : PaperMode.UseDocumentSettings;
        bool customPrint = printing && OnPrintRequestedWithoutDriver.HasDelegate &&
            Printer is null && Services.GetService<IReportPrinter>() is null;
        if (ResolvedOptions.AllowPaperSelection && !customPrint)
        {
            try
            {
                var range = printing ? PrintRange : OutputRange;
                var source = ActivePreparedReport;
                if (source is null || source.HasPageForms)
                {
                    int end = Math.Min(range?.To ?? PageCount, PageCount);
                    for (int i = (range?.From ?? 1) - 1; i < end; i++)
                    {
                        if (source is null)
                        {
                            var page = GetOutputReport().Pages[i];
                            if (!page.HasPageForm) continue;
                            _paperPage = page;
                        }
                        else
                        {
                            if (!source.HasPageForm(i)) continue;
                            using var pages = source.OpenPages([i]);
                            _paperPage = pages[0];
                        }
                        return Task.CompletedTask;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "Could not open the selected page form.");
                _lastError = Text("Could not prepare the export. Check the settings and try again.");
                return Task.CompletedTask;
            }
        }
        return ApplyPaperAsync(_initialPaper);
    }

    private Task ApplyPaperAsync(PaperMode mode)
    {
        _paperPage = null;
        return _paperPrinting ? PrintCoreAsync(mode) : ExportPdfCoreAsync(mode);
    }
}
