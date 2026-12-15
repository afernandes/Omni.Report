using Reporting.Layout;
using Reporting.Rendering;
using Reporting.Samples.Minimal;

using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
DispatchNote.Draw(recorder);
StockCountSheet.Draw(recorder);
RenderedReportFile.Save(recorder.ToRenderedReport("Inventory"), args[0]);
