using Reporting.Layout;
using Reporting.Printing;
using Reporting.Printing.WindowsSpooler;

var driver = new WindowsSpoolerPrinter();
using var report = RenderedReportFile.OpenPackage(args[0]);
report.Validate();
if (driver.Driver != "windows-spooler" || report.PageCount != 2)
{
    throw new InvalidOperationException("Windows print driver or document unavailable.");
}

// Printing is opt-in and restricted to the virtual PDF queue.
if (args.Length == 2)
{
    var options = new PrintOptions("Microsoft Print to PDF") { OutputFile = args[1] };
    var result = await driver.PrintPreparedAsync(report, options);
    if (!result.Succeeded || result.PagesPrinted != report.PageCount)
    {
        throw new IOException(result.ErrorMessage, result.Exception);
    }
}
