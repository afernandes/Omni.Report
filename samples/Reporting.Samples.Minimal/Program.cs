using System.Runtime.InteropServices;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Samples.Minimal;

bool direct = args is ["direct", ..];
if (direct)
{
    args = args[1..];
}
Action<IRenderingContext> draw = direct ? StockCountSheet.Draw : DispatchNote.Draw;

try
{
    switch (args)
    {
        case []:
        case ["pdf"]:
        case ["pdf", _]:
            var defaultFile = direct ? "stock-count.pdf" : "dispatch-note.pdf";
            var path = Path.GetFullPath(args.Length == 2 ? args[1] : defaultFile);
            using (var file = File.Create(path))
            using (var canvas = new SkiaPdfRenderingContext(file))
            {
                draw(canvas);
            }
            Console.WriteLine(path);
            return 0;
#if WINDOWS
        case ["printers"]:
            WindowsPrinter.List();
            return 0;
        case ["print", _]:
        case ["print", _, _]:
            var documentName = direct ? "Stock count sheet" : "Dispatch note DN-1042";
            WindowsPrinter.Print(args[1], args.Length == 3 ? args[2] : null, documentName, draw);
            Console.WriteLine($"Sent to {args[1]}.");
            return 0;
#else
        case ["printers" or "print", ..]:
            Console.Error.WriteLine("Native printing requires the Windows build with printing enabled. Use pdf to export the document.");
            return 2;
#endif
        default:
#if WINDOWS
            Console.Error.WriteLine("Usage: [direct] pdf [file] | printers | [direct] print <printer-name> [output-file]");
#else
            Console.Error.WriteLine("Usage: [direct] pdf [file]");
#endif
            return 2;
    }
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
    or InvalidOperationException or ExternalException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
