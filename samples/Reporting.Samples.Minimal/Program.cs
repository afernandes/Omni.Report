using System.Runtime.InteropServices;
using Reporting.Rendering.Skia;
using Reporting.Samples.Minimal;

try
{
    switch (args)
    {
        case []:
        case ["pdf"]:
        case ["pdf", _]:
            var path = Path.GetFullPath(args.Length == 2 ? args[1] : "dispatch-note.pdf");
            using (var file = File.Create(path))
            using (var canvas = new SkiaPdfRenderingContext(file))
            {
                DispatchNote.Draw(canvas);
            }
            Console.WriteLine(path);
            return 0;
#if WINDOWS
        case ["printers"]:
            WindowsPrinter.List();
            return 0;
        case ["print", _]:
        case ["print", _, _]:
            WindowsPrinter.Print(args[1], args.Length == 3 ? args[2] : null);
            Console.WriteLine($"Sent to {args[1]}.");
            return 0;
#else
        case ["printers" or "print", ..]:
            Console.Error.WriteLine("Native printing in this sample requires Windows. Use pdf to export the document.");
            return 2;
#endif
        default:
            Console.Error.WriteLine("Usage: pdf [file] | printers | print <printer-name> [output-file]");
            return 2;
    }
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
    or InvalidOperationException or ExternalException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
