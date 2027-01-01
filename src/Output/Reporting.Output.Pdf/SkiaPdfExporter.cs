using System.Diagnostics;
using System.Diagnostics.Metrics;
using Reporting.Output;
using SkiaSharp;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Rendering.Skia;

namespace Reporting.Output.Pdf;

/// <summary>
/// Vector-native PDF exporter using SkiaSharp's <see cref="SKDocument"/>. Replays each
/// <see cref="LayoutPrimitive"/> directly onto the PDF page's <see cref="SKCanvas"/> — text
/// stays selectable and shapes remain vector, unlike <c>SkiaRenderingContext.ToPdfBytes()</c>
/// which rasterizes each page first.
/// </summary>
public sealed class SkiaPdfExporter : IConfigurablePdfExporter
{
    /// <summary>PDFs measure coordinates in PostScript points (1pt = 1/72 inch).</summary>
    public const float PdfDpi = 72f;

    private static readonly Meter Meter = new("OmniReport");
    private static readonly Histogram<double> PhaseTime = Meter.CreateHistogram<double>("omnireport.pdf.duration", "ms");
    private readonly PdfExportOptions _options;

    private static void RecordTime(string phase, TimeSpan elapsed) =>
        PhaseTime.Record(elapsed.TotalMilliseconds, new KeyValuePair<string, object?>("phase", phase));

    public SkiaPdfExporter(PdfExportOptions? options = null)
    {
        _options = options ?? PdfExportOptions.Default;
        _options.Validate();
    }

    internal PdfExportOptions Options => _options;

    public PdfProfile Profile => _options.Profile;
    public bool AllowProfileSelection => _options.AllowProfileSelection;

    public IProfiledPdfExporter WithProfile(PdfProfile profile) =>
        new SkiaPdfExporter(_options.ForPurpose(PdfPurpose.Download, profile));

    public IConfigurablePdfExporter WithOptions(PdfOperationBuilder operation) =>
        new SkiaPdfExporter(operation.ApplyTo(_options));

    public string Format => "pdf";
    public string FileExtension => ".pdf";
    public string ContentType => "application/pdf";

    public void Export(RenderedReport report, Stream output)
        => ExportCore(report, output, CancellationToken.None);

    /// <summary>Skia's <c>SKDocument</c> writes to the stream synchronously — there is no async PDF writer to
    /// await. What this override buys is <b>cancellation</b>: a long render aborts at the next page boundary
    /// instead of running to completion after the client has gone away.</summary>
    public Task ExportAsync(RenderedReport report, Stream output, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ExportCore(report, output, cancellationToken);
        return Task.CompletedTask;
    }

    private void ExportCore(RenderedReport report, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        WriteReport(report.Name, report.Pages, output, cancellationToken);
    }

    /// <summary>Reads the selection twice, first for font usage and destinations, then for vector drawing.</summary>
    public Task ExportPagesAsync(string reportName, IReadOnlyList<RenderedPage> pages, Stream output,
        CancellationToken cancellationToken = default)
    {
        WriteReport(reportName, pages, output, cancellationToken);
        return Task.CompletedTask;
    }

    private void WriteReport(string reportName, IReadOnlyList<RenderedPage> pages, Stream output,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();
        if (_options.Profile == PdfProfile.PdfA2b && pages.Count == 0)
            throw new InvalidOperationException("PDF/A-2b requires at least one page.");
        if (_options.Profile == PdfProfile.PdfA2b && _options.ArchiveValidator is { } validator)
        {
            using var staging = new PdfValidationBuffer(_options.MaxValidationBytes);
            Render(reportName, pages, staging, cancellationToken);
            staging.Deliver(output, validator, cancellationToken);
            return;
        }
        Render(reportName, pages, output, cancellationToken);
    }

    private void Render(string reportName, IReadOnlyList<RenderedPage> pages, Stream output,
        CancellationToken cancellationToken)
    {
        using var operation = Reporting.Diagnostics.ReportTelemetry.Start("export", cancellationToken);

        var navigation = new PdfNavigation();
        var reading = new Stopwatch();
        var collecting = new Stopwatch();
        IEnumerable<RenderedPage> ReadPages()
        {
            for (int index = 0; index < pages.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                reading.Start();
                var page = pages[index];
                reading.Stop();
                cancellationToken.ThrowIfCancellationRequested();
                yield return page;
            }
            cancellationToken.ThrowIfCancellationRequested();
        }

        var metadata = PdfProfileRendering.CreateMetadata(_options, reportName);

        // Subset typefaces must outlive Close().
        var phase = Stopwatch.StartNew();
        using var fonts = PreparePages(ReadPages(), navigation, collecting);
        phase.Stop();
        RecordTime("prepareRead", reading.Elapsed);
        var preparation = phase.Elapsed - reading.Elapsed;
        RecordTime("navigation", _options.SubsetFonts ? collecting.Elapsed : preparation);
        if (_options.SubsetFonts) RecordTime("fonts", preparation - collecting.Elapsed);
        reading.Reset();
        cancellationToken.ThrowIfCancellationRequested();
        Func<SKTypeface, SKTypeface>? substituteTypeface = fonts is null ? null : fonts.Substitute;

        using var document = SKDocument.CreatePdf(PdfWriteStream.For(output), metadata);
        if (document is null)
        {
            throw new InvalidOperationException("Failed to create a PDF document — Skia returned null.");
        }

        try
        {
            phase.Restart();
            foreach (var page in ReadPages())
            {
                var widthPt = page.PageSetup.PageWidth.ToPoints();
                var heightPt = page.ResolvePageSetup().PageHeight.ToPoints();

                using var canvas = document.BeginPage((float)widthPt, (float)heightPt);
                canvas.Clear(SKColors.White);
                if (_options.IncludePageForm)
                {
                    SkiaPageFormRenderer.Draw(canvas, page.PageSetup, PdfDpi, _options.FormDestination,
                        _options.EffectivePaper, _options.MaxImageDpi);
                }
                SkiaWatermarkRenderer.Draw(canvas, page.PageSetup, (float)heightPt, PdfDpi,
                    Reporting.Paper.WatermarkLayer.Background, substituteTypeface: substituteTypeface, maxImageDpi: _options.MaxImageDpi);
                RenderedReportPlayer.DrawWithClips(page.Primitives,
                    (bounds, radius) => SkiaPrimitiveRenderer.BeginClip(canvas, bounds, radius, PdfDpi), canvas.Restore,
                    primitive => Replay(canvas, primitive, substituteTypeface));
                SkiaWatermarkRenderer.Draw(canvas, page.PageSetup, (float)heightPt, PdfDpi,
                    Reporting.Paper.WatermarkLayer.Foreground, substituteTypeface: substituteTypeface, maxImageDpi: _options.MaxImageDpi);
                navigation.Annotate(canvas, page);
                document.EndPage();
                if (output is PdfValidationBuffer staging) staging.CheckLimit();
            }
            phase.Stop();
            RecordTime("renderRead", reading.Elapsed);
            RecordTime("render", phase.Elapsed - reading.Elapsed);
            phase.Restart();
            document.Close();
            RecordTime("close", phase.Elapsed);
        }
        catch
        {
            document.Abort();
            throw;
        }
        operation.Complete();
    }

    private PdfFontSubsetter? PreparePages(IEnumerable<RenderedPage> pages, PdfNavigation navigation, Stopwatch collecting)
    {
        if (!_options.SubsetFonts)
        {
            foreach (var page in pages) navigation.Collect(page);
            return null;
        }

        // Share the first pass with font collection, including forward references.
        return PdfFontSubsetter.Create(CollectDestinations(), PdfDpi);

        IEnumerable<RenderedPage> CollectDestinations()
        {
            foreach (var page in pages)
            {
                collecting.Start();
                navigation.Collect(page);
                collecting.Stop();
                yield return page;
            }
        }
    }

    private void Replay(SKCanvas canvas, LayoutPrimitive primitive, Func<SKTypeface, SKTypeface>? substituteTypeface)
    {
        switch (primitive)
        {
            case DrawTextPrimitive t:
                SkiaPrimitiveRenderer.DrawText(canvas, t.Text, t.Bounds, t.Style, PdfDpi, substituteTypeface);
                break;
            case DrawLinePrimitive l:
                SkiaPrimitiveRenderer.DrawLine(canvas, l.From, l.To, l.Pen, PdfDpi);
                break;
            case DrawRectanglePrimitive r:
                SkiaPrimitiveRenderer.DrawRectangle(canvas, r.Bounds, r.CornerRadius, r.Pen, r.Fill, PdfDpi);
                break;
            case DrawEllipsePrimitive e:
                SkiaPrimitiveRenderer.DrawEllipse(canvas, e.Bounds, e.Pen, e.Fill, PdfDpi);
                break;
            case DrawImagePrimitive i:
                if (i.Data.Count > 0)
                {
                    var copy = new byte[i.Data.Count];
                    for (int k = 0; k < copy.Length; k++)
                    {
                        copy[k] = i.Data[k];
                    }
                    SkiaPrimitiveRenderer.DrawImage(canvas, copy, i.Bounds, PdfDpi, i.Sizing, i.Angle, null, _options.MaxImageDpi);
                }
                break;
            case DrawPathPrimitive path:
                SkiaPrimitiveRenderer.DrawPath(canvas, path.BuildPath, path.Pen, path.Fill, PdfDpi);
                break;
            case DrawPolygonPrimitive poly:
                SkiaPrimitiveRenderer.DrawPath(canvas, poly.BuildPath, poly.Pen, poly.Fill, PdfDpi);
                break;
        }
    }
}
