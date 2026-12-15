using Reporting.Layout;
using Reporting.Printing;
using Reporting.Printing.WindowsSpooler;

var driver = new WindowsSpoolerPrinter();
var report = RenderedReportFile.Load(args[0]);
if (driver.Driver != "windows-spooler" || report.PageCount != 2)
{
    throw new InvalidOperationException("Windows print driver or document unavailable.");
}

// Printing is opt-in and restricted to the virtual PDF queue.
if (args.Length == 2)
{
    var options = new PrintOptions("Microsoft Print to PDF") { OutputFile = args[1] };
    var result = await driver.PrintAsync(report, options);
    if (!result.Succeeded || result.PagesPrinted != report.PageCount)
    {
        throw new IOException(result.ErrorMessage, result.Exception);
    }
}
