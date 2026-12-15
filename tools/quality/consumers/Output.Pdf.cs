using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;

new SkiaPdfExporter().ExportToFile(RenderedReportFile.Load(args[0]), args[1]);
