using BenchmarkDotNet.Running;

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
