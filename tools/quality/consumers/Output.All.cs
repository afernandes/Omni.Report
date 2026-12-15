using Microsoft.Extensions.DependencyInjection;
using Reporting.Layout;
using Reporting.Output;

var report = RenderedReportFile.Load(args[0]);
var services = new ServiceCollection().AddOmniReportExporters();
var formats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (var exporter in services.Select(service => service.ImplementationInstance).OfType<IReportExporter>())
{
    if (!formats.Add(exporter.Format) || exporter.ExportToBytes(report).Length == 0)
    {
        throw new InvalidDataException($"Duplicate or empty export for {exporter.Format}.");
    }
}
if (formats.Count != 9)
{
    throw new InvalidDataException($"Expected nine exporters, got {formats.Count}.");
}
Console.WriteLine(string.Join(", ", formats.Order()));
