using Reporting.Layout;
using Reporting.Output;
using Reporting.Printing;

namespace Reporting.Viewer.Blazor;

public partial class ReportViewer
{
    private string _outputMode = "all";
    private string _outputRange = "";

    private void ClearOutputError() => _lastError = null;

    private bool ShowOutputSelector => PageCount > 1 && ResolvedOptions.ShowOutputPageSelector
        && PrintOptions?.PageRange is null && !OnPrintRequestedWithoutDriver.HasDelegate;

    private bool InvalidOutputRange => ShowOutputSelector && _outputMode == "range" &&
        (!PageRange.TryParse(_outputRange, out var range) || range.To > PageCount);

    private PageRange? OutputRange => !ShowOutputSelector ? null : _outputMode switch
    {
        "current" => PageRange.Single(CurrentPage),
        "range" => PageRange.Parse(_outputRange),
        _ => null
    };

    private PageRange? PrintRange => PrintOptions?.PageRange is { } range
        ? new PageRange(range.From, range.To) : OutputRange;

    private bool FitsOutputBudget(PageRange? range)
    {
        if (ActivePreparedReport is not RepDocPageSource package ||
            package.CanMaterialize((range?.From ?? 1) - 1, range?.Count ?? package.PageCount))
        {
            return true;
        }

        _lastError = Text("Too many pages to load at once. Select a smaller range.");
        return false;
    }

    private async Task PrintPreparedSelectionAsync(IReportPrinter printer, IPreparedPageSource source,
        PrintOptions options)
    {
        var range = PrintRange;
        if (range?.To > source.PageCount) throw new ArgumentOutOfRangeException(nameof(options));
        var indexes = range is { } selected ? Enumerable.Range(selected.From - 1, selected.Count) : null;
        if (printer is not IPageReportPrinter && !FitsOutputBudget(range)) return;
        if (source is RepDocPageSource package) package.Validate(indexes);
        var result = await printer.PrintPreparedAsync(source, options with { PageRange = null }, indexes);
        if (!result.Succeeded)
        {
            _lastError = result.ErrorMessage ?? Text("The printer could not print the report. Please try again.");
        }
    }
}
