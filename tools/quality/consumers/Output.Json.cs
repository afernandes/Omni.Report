using System.Text.Json;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Json;

using var report = RenderedReportFile.OpenPackage(args[0], new RepDocLimits { MaxMaterializedBytes = 1 });
using var output = new MemoryStream();
await new JsonExporter().ExportAsync(report, output);
using var json = JsonDocument.Parse(output.ToArray());
var root = json.RootElement;
var pages = root.GetProperty("pages");
if (root.GetProperty("pageCount").GetInt32() != 2 || pages.GetArrayLength() != 2 ||
    !pages[0].GetRawText().Contains("DN-1042", StringComparison.Ordinal) ||
    !pages[1].GetRawText().Contains("Stock count sheet", StringComparison.Ordinal))
{
    throw new InvalidDataException("The two recorded pages lost their content or order.");
}

using var selection = new MemoryStream();
await new JsonExporter().ExportAsync(report, selection, PageRange.Single(2));
using var selected = JsonDocument.Parse(selection.ToArray());
var selectedPages = selected.RootElement.GetProperty("pages");
if (selectedPages.GetArrayLength() != 1 ||
    !selectedPages[0].GetRawText().Contains("Stock count sheet", StringComparison.Ordinal))
{
    throw new InvalidDataException("Expected only the stock count sheet.");
}
