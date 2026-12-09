using System.Drawing.Printing;
using Reporting.Rendering;
using Reporting.Rendering.Gdi;

namespace Reporting.Samples.Minimal;

internal static class WindowsPrinter
{
    public static void List()
    {
        foreach (string printer in PrinterSettings.InstalledPrinters)
        {
            Console.WriteLine(printer);
        }
    }

    public static void Print(string printerName, string? outputFile, string documentName, Action<IRenderingContext> draw)
    {
        using var job = new PrintDocument
        {
            DocumentName = documentName,
            PrintController = new StandardPrintController()
        };
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        job.PrinterSettings.PrinterName = printerName;
        if (!job.PrinterSettings.IsValid)
        {
            throw new ArgumentException($"Printer '{printerName}' is not installed.");
        }

        if (outputFile is not null)
        {
            job.PrinterSettings.PrintToFile = true;
            job.PrinterSettings.PrintFileName = Path.GetFullPath(outputFile);
        }

        var paper = job.PrinterSettings.PaperSizes.Cast<PaperSize>().FirstOrDefault(size => size.Kind == PaperKind.A4)
            ?? throw new InvalidOperationException($"Printer '{printerName}' does not offer A4 paper.");
        job.DefaultPageSettings.PaperSize = paper;
        job.DefaultPageSettings.Landscape = false;
        job.PrintPage += (_, page) =>
        {
            var graphics = page.Graphics ?? throw new InvalidOperationException("The printer did not provide a drawing surface.");
            using var canvas = new GdiRenderingContext(graphics);
            // Canvas coordinates start at the paper edge; the printer starts at its printable area.
            graphics.TranslateTransform(-page.PageSettings.HardMarginX * graphics.DpiX / 100f,
                -page.PageSettings.HardMarginY * graphics.DpiY / 100f);
            draw(canvas);
        };
        job.Print();
    }
}
