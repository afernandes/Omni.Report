using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Printing;

namespace Reporting.Viewer.Blazor;

/// <summary>
/// Razor component that displays a paginated <see cref="RenderedReport"/>, exposes a
/// navigation/zoom toolbar, and lets the user export PDF/XLSX or print through
/// a configured printer or the browser.
/// </summary>
public partial class ReportViewer : ComponentBase, IDisposable
{
    private IPdfExporterFactory PdfFactory => Services.GetService<IPdfExporterFactory>() ?? BrowserReportOutput.Default;
    private IPagePreviewRenderer? PreviewRenderer => Services.GetService<IPagePreviewRenderer>();
    private ReportViewerOptions GlobalOptions => Services.GetService<ReportViewerOptions>() ?? ReportViewerOptions.Default;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private ILogger<ReportViewer> Logger { get; set; } = default!;
    [Inject] private IServiceProvider Services { get; set; } = default!;

    /// <summary>The paginated report to display. When null the viewer shows an empty state.</summary>
    [Parameter] public RenderedReport? Report { get; set; }

    /// <summary>A prepared document borrowed from the host. Takes precedence over Report when both
    /// are supplied. The host must keep it open until it is replaced or the viewer is removed.</summary>
    [Parameter] public IPreparedPageSource? PreparedReport { get; set; }

    /// <summary>Optional per-instance options. Falls back to the DI-registered defaults.</summary>
    [Parameter] public ReportViewerOptions? Options { get; set; }

    /// <summary>Handles printing instead of the browser when no printer is configured.</summary>
    [Parameter] public EventCallback OnPrintRequestedWithoutDriver { get; set; }

    /// <summary>Optional explicit printer override (otherwise resolved from DI).</summary>
    [Parameter] public IReportPrinter? Printer { get; set; }

    /// <summary>Options for the configured printer. The browser uses the page range and document
    /// name; the user selects the destination and copies in the browser dialog.</summary>
    [Parameter] public PrintOptions? PrintOptions { get; set; }

    /// <summary>Raised after the file is generated, including when the browser download could not start.</summary>
    [Parameter] public EventCallback<ReportExportEventArgs> OnExported { get; set; }

    // ── State ───────────────────────────────────────────────────────────────────

    private ViewerPageCache? _pages;
    private IReadOnlyList<ReportSection> _sections = [];
    private int _selectedSection = -1;
    private ElementReference _sectionTarget;
    private bool _focusSection;
    private string? _pageImage;
    private int _displayWidth;
    private double _pageAspectRatio;
    private ElementReference _pageWrap;
    private string? _pageError;
    private bool _disposed;
    private float _renderDpi;
    private ReportViewerPageFormat _pageFormat;
    private bool _svgInteractionInitialized;
    private int _currentPageIndex;
    private int _zoomPercent = 100;
    private ReportViewerZoomMode _zoomMode;
    private bool _zoomMeasurementFailed;
    private bool _busy;
    private string? _lastError;
    private object? _source;
    private ViewerText _text = default!;

    private ReportViewerOptions ResolvedOptions => Options ?? GlobalOptions;

    private int PageCount => _pages?.Count ?? 0;
    private int CurrentPage => PageCount == 0 ? 0 : _currentPageIndex + 1;
    private string PageDescription => PageCount == 0 ? Text("0 pages") : Text("Page {0} of {1}", CurrentPage, PageCount);
    private IEnumerable<int> ZoomLevels => (ResolvedOptions.ZoomPresets ?? [])
        .Where(level => level is >= 25 and <= 400).Append(_zoomPercent).Distinct().Order();

    private string Text(string key, params object[] arguments) =>
        _text.Get(key, arguments);

    private string ZoomSelection
    {
        get => _zoomMode == ReportViewerZoomMode.Manual ? _zoomPercent.ToString(CultureInfo.InvariantCulture) : _zoomMode.ToString();
        set
        {
            _zoomMeasurementFailed = false;
            if (value == nameof(ReportViewerZoomMode.FitWidth))
            {
                _zoomMode = ReportViewerZoomMode.FitWidth;
            }
            else if (value == nameof(ReportViewerZoomMode.FitPage))
            {
                _zoomMode = ReportViewerZoomMode.FitPage;
            }
            else if (int.TryParse(value, CultureInfo.InvariantCulture, out int percent))
            {
                SetManualZoom(percent);
            }
        }
    }

    // ── Lifecycle ───────────────────────────────────────────────────────────────

    protected override void OnInitialized()
    {
        _text = new ViewerText(Services);
        _zoomPercent = Clamp(ResolvedOptions.InitialZoomPercent);
        _zoomMode = ResolvedOptions.InitialZoomMode;
    }

    protected override async Task OnParametersSetAsync()
    {
        object? input = (object?)PreparedReport ?? Report;
        bool changed = !ReferenceEquals(_inputDocument, input) || !ReferenceEquals(_inputSource, Source);
        if (changed)
        {
            ResetExecution();
            _inputDocument = input;
            _inputSource = Source;
        }
        RefreshDocument();
        if (_search.Open && !CanOpen(_search.Mode)) CloseSearch();
        if (changed && input is null && Source is not null && !HasEditableParameters)
        {
            await ApplyAsync(Source.StartingValues());
        }
    }

    private void RefreshDocument(ViewerNavigationEntry? restore = null)
    {
        object? source = (object?)ActivePreparedReport ?? Report;
        bool changed = !ReferenceEquals(_source, source);
        if (!changed && _renderDpi.Equals(ResolvedOptions.RenderDpi) && _pageFormat == ResolvedOptions.PageFormat) return;

        if (changed)
        {
            _thumbnails = null;
            _search.Cancel();
            _search = restore?.Search ?? new();
            _focusSearch = _returnToPage = false;
            _restoreScroll = null;
            _revealMatch = _search.ShowingSearch && _search.Current is not null;
            _source = source;
            _outputRange = "";
            _outputMode = source is RepDocPageSource package && !package.CanMaterialize(0, package.PageCount)
                ? "current" : "all";
            _zoomMeasurementFailed = false;
            _currentPageIndex = restore?.PageIndex ?? 0;
            _lastError = null;
            _sections = source switch
            {
                IReportSectionSource mapped => mapped.Sections,
                RenderedReport rendered => rendered.GetSections(),
                _ => []
            };
            UpdateSelectedSection();
            if (restore is not null) _selectedSection = restore.Section;
        }
        _renderDpi = ResolvedOptions.RenderDpi;
        _pageFormat = ResolvedOptions.PageFormat;
        _pages = null;
        _pageImage = null;
        _pageError = null;
        try
        {
            _pages = source switch
            {
                IPreparedPageSource prepared => new ViewerPageCache(prepared, _renderDpi, _pageFormat, PreviewRenderer),
                RenderedReport rendered => new ViewerPageCache(rendered, _renderDpi, _pageFormat, PreviewRenderer),
                _ => null,
            };
            _pages?.SetScale(_zoomPercent / 100.0 * ResolvedOptions.RasterScale);
            LoadPage();
        }
        catch (ArgumentOutOfRangeException ex)
        {
            Logger.LogWarning(ex, "Could not initialize the report preview.");
            _pageError = Text("Could not open the report preview.");
        }
    }

    // ── Navigation ──────────────────────────────────────────────────────────────

    private Task FirstPageAsync() => GoToPageAsync(0);
    private Task PreviousPageAsync() => GoToPageAsync(_currentPageIndex - 1);
    private Task NextPageAsync() => GoToPageAsync(_currentPageIndex + 1);
    private Task LastPageAsync() => GoToPageAsync(PageCount - 1);

    /// <summary>Raised when navigation changes the zero-based page index.</summary>
    [Parameter] public EventCallback<int> PageIndexChanged { get; set; }

    /// <summary>Navigates to a zero-based page within the active document.</summary>
    public Task GoToPageAsync(int index)
    {
        if (PageCount == 0)
        {
            return Task.CompletedTask;
        }
        var clamped = Math.Clamp(index, 0, PageCount - 1);
        if (clamped != _currentPageIndex)
        {
            _currentPageIndex = clamped;
            UpdateSelectedSection();
            LoadPage();
            StateHasChanged();
            return PageIndexChanged.InvokeAsync(clamped);
        }
        return Task.CompletedTask;
    }

    private Task SetPageNumberAsync(string? value) =>
        int.TryParse(value, out var page) ? GoToPageAsync(Math.Max(1, page) - 1) : Task.CompletedTask;

    private Task OnSectionChanged(ChangeEventArgs args) => int.TryParse(args.Value?.ToString(), out int index)
        ? GoToSectionAsync(index) : Task.CompletedTask;

    private async Task GoToSectionAsync(int index)
    {
        if (index >= 0 && index < _sections.Count)
        {
            var sections = _sections;
            await GoToPageAsync(sections[index].PageIndex);
            if (!ReferenceEquals(sections, _sections)) return;
            if (_search.ShowingSections) _search.Reading = true;
            _selectedSection = index;
            _focusSection = true;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await UpdateSearchAsync();
        if (!_svgInteractionInitialized && _pageFormat == ReportViewerPageFormat.Svg
            && (_detailCells.Length > 0 || _copyLayout is not null))
        {
            try
            {
                await using var module = await Js.InvokeAsync<IJSObjectReference>(
                    "import", "./_content/Reporting.Viewer.Blazor/ReportViewer.razor.js");
                await module.InvokeVoidAsync("enableSvgInteraction", _readingArea);
                _svgInteractionInitialized = true;
            }
            catch (JSDisconnectedException) { }
            catch (JSException ex)
            {
                Logger.LogWarning(ex, "Could not initialize SVG text selection and detail navigation.");
            }
        }
        if (_focusParameterButton)
        {
            _focusParameterButton = false;
            await _parameterButton.FocusAsync();
        }
        if (_focusNavigation)
        {
            _focusNavigation = false;
            await (_history.Count > 0 ? _backButton : _readingArea).FocusAsync();
        }
        if (!_focusSection) return;
        _focusSection = false;
        if (_pageImage is not null)
        {
            await _sectionTarget.FocusAsync();
        }
    }

    private string SectionPosition(ReportSection section)
    {
        double width = _displayWidth;
        double height = width / _pageAspectRatio;
        double left = 100 * section.Position.X.ToPixels(_renderDpi) / width;
        double top = 100 * section.Position.Y.ToPixels(_renderDpi) / height;
        return FormattableString.Invariant($"left:{left}%;top:{top}%");
    }

    private void UpdateSelectedSection()
    {
        _focusSection = false;
        _selectedSection = -1;
        for (int i = 0; i < _sections.Count && _sections[i].PageIndex <= _currentPageIndex; i++)
        {
            _selectedSection = i;
            if (_sections[i].PageIndex == _currentPageIndex) break;
        }
    }

    // ── Zoom ────────────────────────────────────────────────────────────────────

    private void SetManualZoom(int percent)
    {
        _zoomMeasurementFailed = false;
        _zoomMode = ReportViewerZoomMode.Manual;
        _zoomPercent = Clamp(percent);
        if (_pages?.SetScale(_zoomPercent / 100.0 * ResolvedOptions.RasterScale) == true)
        {
            LoadPage();
        }
    }

    /// <summary>Adjusts the zoom relative to the current manual or fitted size.</summary>
    public async Task AdjustZoomAsync(int step)
    {
        await StepZoomAsync(step);
        StateHasChanged();
    }

    private async Task StepZoomAsync(int step)
    {
        if (_zoomMode == ReportViewerZoomMode.Manual)
        {
            SetManualZoom(_zoomPercent + step);
            return;
        }

        if (_pageImage is null) return;
        var mode = _zoomMode;
        var image = _pageImage;
        try
        {
            double fitted = await ViewerPageMeasurement.GetZoomPercentAsync(Js, _pageWrap, _displayWidth);
            if (_disposed || mode != _zoomMode || !ReferenceEquals(image, _pageImage) || fitted <= 0) return;
            if ((step > 0 && fitted >= 400) || (step < 0 && fitted <= 25)) return;
            SetManualZoom((int)Math.Clamp(Math.Round(fitted) + step, 25, 400));
        }
        catch (JSDisconnectedException) { }
        catch (JSException ex)
        {
            Logger.LogWarning(ex, "Could not measure the fitted page.");
            _zoomMeasurementFailed = !_disposed && mode == _zoomMode && ReferenceEquals(image, _pageImage);
        }
    }

    private static int Clamp(int z) => Math.Clamp(z, 25, 400);

    // ── Keyboard ────────────────────────────────────────────────────────────────

    private async Task OnKeyDown(KeyboardEventArgs e)
    {
        if (PageCount == 0 || e.AltKey || e.CtrlKey || e.MetaKey || e.ShiftKey) return;
        switch (e.Key)
        {
            case "ArrowLeft":
            case "PageUp":
                await PreviousPageAsync();
                break;
            case "ArrowRight":
            case "PageDown":
            case " ":
                await NextPageAsync();
                break;
            case "Home":
                await FirstPageAsync();
                break;
            case "End":
                await LastPageAsync();
                break;
            case "+":
            case "=":
                await StepZoomAsync(25);
                break;
            case "-":
                await StepZoomAsync(-25);
                break;
        }
    }

    // ── Export / Print ──────────────────────────────────────────────────────────

    private async Task ExportPdfAsync()
    {
        if (PageCount == 0 || InteractionBusy || InvalidOutputRange)
        {
            return;
        }
        var exporter = PdfFactory.CreatePdf(ActivePreparedReport?.Name ?? Report?.Name);
        await RunExportAsync("pdf", exporter);
    }

    // XLSX comes from the host (an IReportExporter with Format "xlsx", e.g. via Output.All's
    // AddOmniReportExporters()): the Viewer does not reference ClosedXML, and the button only shows when a host
    // registered the format.
    private IReportExporter? XlsxExporter => _xlsxExporter ??= ((IEnumerable<IReportExporter>?)Services
        .GetService(typeof(IEnumerable<IReportExporter>)))?
        .FirstOrDefault(e => string.Equals(e.Format, "xlsx", StringComparison.OrdinalIgnoreCase));
    private IReportExporter? _xlsxExporter;

    private async Task ExportXlsxAsync()
    {
        if (PageCount == 0 || InteractionBusy || InvalidOutputRange || XlsxExporter is not { } exporter)
        {
            return;
        }
        await RunExportAsync("xlsx", exporter);
    }

    private async Task PrintAsync()
    {
        if (PageCount == 0 || InteractionBusy || InvalidOutputRange)
        {
            return;
        }
        _busy = true;
        _lastError = null;
        try
        {
            var printer = Printer ?? (IReportPrinter?)Services.GetService(typeof(IReportPrinter));
            if (printer is not null)
            {
                var options = PrintOptions ?? new PrintOptions("Microsoft Print to PDF");
                if (ActivePreparedReport is { } prepared)
                {
                    await PrintPreparedSelectionAsync(printer, prepared, options);
                    return;
                }
                if (OutputRange is { } range) options = options with { PageRange = (range.From, range.To) };
                var result = await printer.PrintAsync(GetOutputReport(), options);
                if (!result.Succeeded)
                {
                    _lastError = result.ErrorMessage ?? Text("The printer could not print the report. Please try again.");
                }
            }
            else if (OnPrintRequestedWithoutDriver.HasDelegate)
            {
                await OnPrintRequestedWithoutDriver.InvokeAsync();
            }
            else
            {
                await PrintInBrowserAsync();
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not print the report.");
            _lastError = ResolvedOptions.ShowExport
                ? Text("Could not print the report. Try again or export the PDF and print it.")
                : Text("Could not print the report. Please try again.");
        }
        finally
        {
            _busy = false;
            if (!_disposed) StateHasChanged();
        }
    }

    private async Task PrintInBrowserAsync()
    {
        var title = PrintOptions?.DocumentName ?? ActivePreparedReport?.Name ?? GetOutputReport().Name;
        var exporter = PdfFactory.CreatePdf(title);
        var range = PrintRange;
        if (exporter is not IPageReportExporter && !FitsOutputBudget(range)) return;
        using var pdf = new MemoryStream();
        if (ActivePreparedReport is { } prepared)
        {
            await exporter.ExportAsync(prepared, pdf, range);
        }
        else if (range is { } selected)
        {
            await exporter.ExportAsync(GetOutputReport(), pdf, selected);
        }
        else
        {
            await exporter.ExportAsync(GetOutputReport(), pdf);
        }

        await using var module = await Js.InvokeAsync<IJSObjectReference>(
            "import", "./_content/Reporting.Viewer.Blazor/reporting-print.js");
        pdf.Position = 0;
        using var stream = new DotNetStreamReference(pdf, leaveOpen: true);
        await module.InvokeVoidAsync("printPdf", CancellationToken.None, stream, title);
    }

    private async Task RunExportAsync(string extension, IReportExporter exporter)
    {
        var source = _source;
        var format = extension.ToUpperInvariant();
        ReportExportEventArgs? exported = null;
        try
        {
            _busy = true;
            _lastError = null;
            StateHasChanged();
            // An async exporter can yield while the host replaces or clears the displayed report.
            var fileName = SafeFileName(ActivePreparedReport?.Name ?? Report?.Name ?? "report") + "." + extension;
            using var output = new MemoryStream();
            if (ActivePreparedReport is { } prepared)
            {
                var range = OutputRange;
                if (exporter is not IPageReportExporter && !FitsOutputBudget(range)) return;
                await exporter.ExportAsync(prepared, output, range);
            }
            else if (OutputRange is { } selected)
            {
                await exporter.ExportAsync(GetOutputReport(), output, selected);
            }
            else
            {
                await exporter.ExportAsync(GetOutputReport(), output);
            }
            var bytes = output.ToArray();
            exported = new ReportExportEventArgs(extension, fileName, bytes)
            {
                BrowserDownloadStarted = await TryStartDownloadAsync(fileName, exporter.ContentType, bytes)
            };
            if (OnExported.HasDelegate)
            {
                await OnExported.InvokeAsync(exported);
            }
            if (!exported.BrowserDownloadStarted && !exported.HandledByHost && ReferenceEquals(source, _source))
            {
                _lastError = Text("The {0} download could not start. Select {0} again to retry.", format);
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not complete the {Format} export.", format);
            if (ReferenceEquals(source, _source))
            {
                _lastError = exported?.BrowserDownloadStarted == true
                    ? Text("The {0} download started, but the application could not finish processing the export.", format)
                    : Text("Could not complete the {0} export. Select {0} again to retry.", format);
            }
        }
        finally
        {
            _busy = false;
            if (!_disposed) StateHasChanged();
        }
    }

    private async Task<bool> TryStartDownloadAsync(string fileName, string mimeType, byte[] bytes)
    {
        try
        {
            await Js.InvokeVoidAsync("omniViewer.download", fileName, mimeType, bytes);
            return true;
        }
        catch (Exception ex) when (ex is JSException or OperationCanceledException or InvalidOperationException)
        {
            Logger.LogWarning(ex, "Could not start the browser download for {FileName}.", fileName);
            return false;
        }
    }

    private static string SafeFileName(string source)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(source.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "report" : sanitized;
    }

    // ── Rendering ───────────────────────────────────────────────────────────────

    private RenderedReport GetOutputReport() => Report
        ?? throw new InvalidOperationException("No report is available.");

    private string? _copyLayout;

    private void LoadPage()
    {
        _detailCells = [];
        _copyLayout = null;
        _pageImage = null;
        _pageError = null;
        if (_pages is null || _pages.Count == 0) return;
        try
        {
            var image = _pages.GetImage(_currentPageIndex);
            _displayWidth = image.DisplayWidth;
            _pageAspectRatio = image.AspectRatio;
            _revealMatch = _search.ShowingSearch && _search.Current?.PageIndex == _currentPageIndex;
            _detailCells = image.DetailCells;
            _copyLayout = image.CopyLayout;
            _pageImage = image.SvgMarkup ?? "data:image/png;base64," + Convert.ToBase64String(image.Png!);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not display page {Page}.", CurrentPage);
            _pageError = Text("Could not display page {0}.", CurrentPage);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _search.Cancel();
        ResetExecution();
        _pages = null;
        _sections = [];
        _thumbnails = null;
        _source = null;
        _pageImage = null;
    }
}
