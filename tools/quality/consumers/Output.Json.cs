using System.Text.Json;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Json;

var report = RenderedReportFile.Load(args[0]);
using var json = JsonDocument.Parse(new JsonExporter().ExportToBytes(report));
var root = json.RootElement;
var pages = root.GetProperty("pages");
if (root.GetProperty("pageCount").GetInt32() != 2 || pages.GetArrayLength() != 2 ||
    !pages[0].GetRawText().Contains("DN-1042", StringComparison.Ordinal) ||
    !pages[1].GetRawText().Contains("Stock count sheet", StringComparison.Ordinal))
{
    throw new InvalidDataException("The two recorded pages lost their content or order.");
}
