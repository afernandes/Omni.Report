using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;

using var package = RenderedReportFile.OpenPackage(args[0], new() { MaxMaterializedBytes = 1 });
IPageReportExporter exporter = new SkiaPdfExporter();
using var output = File.Create(args[1]);
await exporter.ExportAsync(package, output);
using var selection = File.Create(args[2]);
await exporter.ExportAsync(package, selection, PageRange.Single(2));
using var rotated = RenderedReportFile.OpenPackage(args[3], new() { MaxMaterializedBytes = 1 });
using var proof = File.Create(args[4]);
await exporter.ExportAsync(rotated, proof, PageRange.Single(2));
