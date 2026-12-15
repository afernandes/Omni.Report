using Reporting.Layout;
using Reporting.Printing;
using Reporting.Printing.EscPos;

var report = RenderedReportFile.Load(args[0]);
using var buffer = new MemoryStream();
await using var transport = new StreamEscPosTransport(buffer, leaveOpen: true);
var printer = new EscPosPrinter(transport, new EscPosPrinterOptions { ForcedDotWidth = 576 });
var result = await printer.PrintAsync(report, new PrintOptions("esc-pos"));
if (!result.Succeeded || result.PagesPrinted != 2 || buffer.Length == 0)
{
    throw new IOException("ESC/POS did not produce two pages.", result.Exception);
}
Console.WriteLine($"ESC/POS generated {buffer.Length} bytes.");
