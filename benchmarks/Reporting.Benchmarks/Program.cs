using BenchmarkDotNet.Running;

if (args is ["--page-forms"])
{
    Reporting.Benchmarks.PageFormMeasurement.Run();
    return;
}

if (args is ["--reuse-readers", .. var readerArguments])
{
    await Reporting.Benchmarks.DocumentReuse.ReuseReaders.RunAsync(readerArguments);
    return;
}

if (args is ["--reuse-io", .. var diskArguments])
{
    await Reporting.Benchmarks.DocumentReuse.ReuseDisk.RunAsync(diskArguments);
    return;
}

if (args is ["--reuse-burst", .. var burstArguments])
{
    await Reporting.Benchmarks.DocumentReuse.ReuseBurst.RunAsync(burstArguments);
    return;
}

if (args is ["--reuse", .. var reuseArguments])
{
    await Reporting.Benchmarks.DocumentReuse.ReuseMeasurement.RunAsync(reuseArguments);
    return;
}

if (args is ["--globalization", "baseline" or "embedded" or "external", var globalizationCount] &&
    int.TryParse(globalizationCount, out int localizedRows) && localizedRows > 0)
{
    await Reporting.Benchmarks.GlobalizationMeasurement.RunAsync(args[1], localizedRows);
    return;
}

if (args is ["--pdf417", "auto" or "fixed", var parcels] && int.TryParse(parcels, out int parcelCount) && parcelCount > 0)
{
    var sample = new Reporting.Samples.CodeFirst.Reports.Sample40_Shipping(fixedGrid: args[1] == "fixed");
    await Reporting.Benchmarks.LabelMeasurement.RunAsync(sample, parcelCount, args[1]);
    return;
}

if (args is ["--gs1", "37" or "38" or "39", var labelCount] && int.TryParse(labelCount, out int gs1Rows) && gs1Rows > 0)
{
    await Reporting.Benchmarks.LabelMeasurement.RunAsync(Reporting.Samples.CodeFirst.Reports.Gs1LabelExample.All.Single(e => e.Number == args[1]), gs1Rows);
    return;
}

if (args is ["--watermarks", "fixed" or "even" or "last" or "total" or "stored", var rowsText]
    && int.TryParse(rowsText, out int watermarkRows) && watermarkRows > 0)
{
    await Reporting.Benchmarks.WatermarkMeasurement.RunAsync(watermarkRows, args[1]);
    return;
}

if (args is ["--rotation", "baseline" or "turns", var countText] && int.TryParse(countText, out int labels) && labels > 0)
{
    await Reporting.Benchmarks.RotationMeasurement.RunAsync(labels, args[1] == "turns");
    return;
}

if (args is ["--styles", "baseline" or "rules", var sizeText] && int.TryParse(sizeText, out int invoices) && invoices > 0)
{
    await Reporting.Benchmarks.StyleMeasurement.RunAsync(invoices, args[1] == "rules");
    return;
}

if (args is ["--grouped-pages", "stream" or "snapshot" or "cancel", var groupedCount, var groupSize] &&
    int.TryParse(groupedCount, out int groupedRows) && int.TryParse(groupSize, out int batch) && groupedRows > 0 && batch > 0)
{
    await Reporting.Benchmarks.GroupedPageMeasurement.RunAsync(args[1], groupedRows, batch);
    return;
}

if (args is ["--excel", "stream" or "snapshot" or "closedxml", var records, var destination] &&
    int.TryParse(records, out int length) && length > 0)
{
    await Reporting.Benchmarks.ExcelMeasurement.RunAsync(args[1], length, destination);
    return;
}

if (args is ["--sources"])
{
    await Reporting.Benchmarks.SourceMeasurement.RunAsync();
    return;
}

// Opt in only for locally generated stress fixtures. Production package limits stay unchanged.
var largeFixture = args.LastOrDefault() == "--large-fixture" &&
    args[0] is "--repeat-page" or "--pdf-pages";
if (largeFixture) args = args[..^1];

if (args is ["--pdf-projection", var original, var projection])
{
    Reporting.Benchmarks.PdfPreparationExperiment.Create(original, projection);
    return;
}

if (args is ["--pdf-pages", "materialized" or "indexed" or "indexed-archive" or "uncached" or "projected", var inputPath, var pdfPath, .. var interval] && interval.Length <= 1)
{
    await Reporting.Benchmarks.PdfPageMeasurement.RunAsync(args[1], inputPath, pdfPath, interval.FirstOrDefault(), largeFixture);
    return;
}

if (args is ["--repeat-page", var sourcePath, var copies, var targetPath] && int.TryParse(copies, out int repeatCount))
{
    await Reporting.Benchmarks.RepDocMeasurement.RunAsync("repeat", repeatCount, targetPath, sourcePath, largeFixture);
    return;
}

if (args is ["--repdoc", "labels" or "sales" or "sales-rich" or "container" or "plain" or "rich" or "mixed" or "receipt", var packageSize, .. var output] && output.Length <= 1 && int.TryParse(packageSize, out int size))
{
    await Reporting.Benchmarks.RepDocMeasurement.RunAsync(args[1], size, output.FirstOrDefault());
    return;
}

if (args is ["--rich-text", "plain" or "rich", var rowCount] && int.TryParse(rowCount, out int rows))
{
    await Reporting.Benchmarks.RichTextMeasurement.RunAsync(args[1], rows);
    return;
}

// Entry point for the benchmark harness. Run from the repo root:
//
//   dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --filter "*Pagination*"
//   dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --list flat
//
// No filter starts BenchmarkDotNet's interactive picker. Results land in
// BenchmarkDotNet.Artifacts/results (markdown + CSV), which is git-ignored.
if (args is ["--prepared-json", var mode, var count] &&
    mode is "snapshot" or "incremental" && int.TryParse(count, out int pageCount) && pageCount > 0)
{
    await Reporting.Benchmarks.PreparedJsonMeasurement.RunAsync(mode, pageCount);
    return;
}

if (args is ["--pagination-baseline", "single" or "double"] or ["--pagination-baseline", "single" or "double", "--steady"])
{
    await Reporting.Benchmarks.PaginationMeasurement.RunAsync(args[1], steady: args.Length == 3);
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);

/// <summary>Marker for <see cref="BenchmarkSwitcher.FromAssembly"/>.</summary>
public partial class Program;
