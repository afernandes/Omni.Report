using System.Diagnostics;
using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

internal sealed class ViewerSearchState
{
    private const int Limit = 1000;
    private CancellationTokenSource? _request;
    public string Query { get; private set; } = "";
    public bool MatchCase { get; private set; }
    public bool WholeWord { get; private set; }
    public bool Open { get; set; }
    public ViewerNavigationMode Mode { get; set; }
    public bool ShowingSections => Mode == ViewerNavigationMode.Sections;
    public bool ShowingSearch => Mode == ViewerNavigationMode.Search;
    public HashSet<int> CollapsedSections { get; } = [];
    public bool Reading { get; set; }
    public double[]? OriginScroll { get; set; }
    public int OriginSection { get; set; } = -1;
    public int Origin { get; set; }
    public int Offset { get; private set; }
    public int Scanned { get; private set; }
    public bool Running => _request is not null;
    public bool More { get; private set; }
    public bool Incomplete { get; private set; }
    public bool Failed { get; private set; }
    public bool Started { get; private set; }
    public List<ReportSearchMatch> Matches { get; } = [];
    public int Index { get; set; } = -1;
    public ReportSearchMatch? Current => Index >= 0 && Index < Matches.Count ? Matches[Index] : null;

    public void Change(string query, bool matchCase, bool wholeWord)
    {
        Cancel();
        Query = query;
        MatchCase = matchCase;
        WholeWord = wholeWord;
        Reset();
        Started = false;
        Offset = 0;
    }

    private void Reset()
    {
        Scanned = 0;
        Index = -1;
        Matches.Clear();
        More = Incomplete = Failed = false;
    }

    public void Cancel()
    {
        if (_request is not { } request) return;
        _request = null;
        Incomplete = true;
        request.Cancel();
    }

    public async Task RunAsync(object source, bool resume, Action progress, Action<Exception> error)
    {
        if (string.IsNullOrWhiteSpace(Query) || Running) return;
        var after = resume && More ? Matches.LastOrDefault() : null;
        Offset = after is null ? 0 : Offset + Matches.Count;
        Reset();
        Started = true;
        using var request = new CancellationTokenSource();
        _request = request;
        var search = new ReportTextSearch(Query.Trim(), MatchCase, WholeWord);
        var token = request.Token;
        try
        {
            var batches = source is IPreparedPageSource prepared
                ? search.Find(prepared, after, token)
                : search.Find((RenderedReport)source, after, token);
            var clock = Stopwatch.StartNew();
            await Task.Yield();
            foreach (var batch in batches)
            {
                token.ThrowIfCancellationRequested();
                foreach (var match in batch.Matches)
                {
                    if (Matches.Count == Limit)
                    {
                        More = true;
                        return;
                    }
                    Matches.Add(match);
                }
                Scanned = batch.PagesScanned;
                if (clock.ElapsedMilliseconds < 40) continue;
                progress();
                await Task.Delay(1, token);
                clock.Restart();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (token.IsCancellationRequested) return;
            Failed = true;
            error(ex);
        }
        finally
        {
            if (ReferenceEquals(_request, request)) _request = null;
        }
    }
}
