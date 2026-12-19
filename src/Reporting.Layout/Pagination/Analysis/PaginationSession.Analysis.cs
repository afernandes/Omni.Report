using Reporting.Data;
using Reporting.Layout.Internal;
using Reporting.Layout.Tabular;
using Reporting.Rendering;

namespace Reporting.Layout.Pagination;

internal sealed partial class PaginationSession
{
    internal async Task<AnalysisTable> ProjectAsync(PaginationRequest request,
        Func<ReportDefinition, AnalysisColumn, bool> authorize, CancellationToken token, IAnalysisSink? sink = null)
    {
        token.ThrowIfCancellationRequested();
        var definition = request.Definition;
        var projection = definition.Analysis ?? throw new InvalidOperationException("No analysis projection was declared.");
        projection.Validate();
        foreach (var column in projection.Columns)
        {
            if (!authorize(definition, column))
            {
                throw new UnauthorizedAccessException("The host denied access to an analysis column.");
            }
        }
        if (request.DataSources.IsSample)
        {
            throw new InvalidOperationException("Analysis requires an explicitly authorized full run, not a preview sample.");
        }
        AnalysisRules.Validate(definition, projection, _compiler, token);
        request = InitializeRequest(request, token);
        var matrix = projection.MatrixId is { } id ? MatrixAnalysis.Resolve(definition, id) : null;
        string[] names = matrix?.Master is { } master ? [master.ParentSource, projection.DataSetName] : [projection.DataSetName];
        if (names.Any(name => !request.DataSources.TryGet(name, out _)))
        {
            throw new InvalidOperationException("The analysis dataset is unavailable.");
        }
        if (sink is not null && matrix is null && projection.GroupColumn is null &&
            TryGetSequentialSource(request) is { } source)
        {
            var streaming = new AnalysisCollector(projection, sink);
            await using var reader = ReadSequentialRows(source, token).GetAsyncEnumerator(token);
            await ExecutePassAsync(request, [], _preparedSources, new AverageWidthTextMeasurer(), 0, reader, streaming)
                .ConfigureAwait(false);
            return streaming.Finish();
        }
        var inputs = await MaterializeAsync(request, token, names).ConfigureAwait(false);
        _preparedSources = PrepareDataSets(request, inputs);
        IAnalysisCollector collector = matrix is null
            ? new AnalysisCollector(projection, sink)
            : new MatrixAnalysisCollector(projection, matrix, definition, _preparedSources, _templates, token);
        if (matrix is { Master: null })
        {
            var (context, _) = PreparePass(request, [], _preparedSources, 0);
            collector.Start(context);
            if (IsBandVisible(matrix.Band, context)) collector.Add(context, _evaluator, token);
            return FinishProjection(collector, matrix, sink, token);
        }
        var rows = BuildIterationRows(request, _preparedSources);
        await ExecutePassAsync(request, rows, _preparedSources, new AverageWidthTextMeasurer(), 0, null, collector)
            .ConfigureAwait(false);
        return FinishProjection(collector, matrix, sink, token);
    }

    private static AnalysisTable FinishProjection(IAnalysisCollector collector, MatrixAnalysis? matrix,
        IAnalysisSink? sink, CancellationToken token)
    {
        var table = collector.Finish();
        if (matrix is not null && sink is not null)
        {
            sink.Start(table with { Rows = [] });
            foreach (var row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                sink.WriteRow(row);
            }
        }
        return table;
    }
}
