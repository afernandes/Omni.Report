using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Output;

namespace Reporting.Viewer.Blazor;

public partial class ReportViewer
{
    private IReportExporter[]? _additionalExports;
    private int _exportSelection;

    private IReportExporter[] AdditionalExports => _additionalExports ??= Services.GetServices<IReportExporter>()
        .Where(exporter => exporter.Format is "docx" or "html" or "svg")
        .DistinctBy(exporter => exporter.Format)
        .OrderBy(exporter => exporter.Format, StringComparer.Ordinal)
        .ToArray();

    private Task ExportAdditionalAsync(ChangeEventArgs args)
    {
        _exportSelection++;
        if (!ResolvedOptions.ShowExport || !ResolvedOptions.ShowAdditionalExports ||
            InteractionBusy || PageCount == 0 || InvalidOutputRange)
        {
            return Task.CompletedTask;
        }

        var exporter = AdditionalExports.FirstOrDefault(item => item.Format == args.Value as string);
        return exporter is null ? Task.CompletedTask : RunExportAsync(exporter.Format, exporter);
    }
}
