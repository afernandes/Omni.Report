using Reporting.Expressions;
using Reporting.Layout.Internal;
using Reporting.Paper;

namespace Reporting.Layout.Pagination;

/// <summary>Isolates physical page bindings from mutable row state and optional deferred storage.</summary>
internal sealed class WatermarkPass : IDisposable
{
    private readonly WatermarkResolver _resolver;
    private readonly ReportExpressionContext _context;
    private readonly PageSetup _setup;
    private readonly int _offset;
    private readonly List<int> _depths = [];
    private readonly PreparedReport? _storage;

    internal WatermarkPass(ReportDefinition definition, WatermarkResolver resolver, ReportExpressionContext source,
        int offset, int total, PreparedReportOptions? storage, CancellationToken token)
    {
        _resolver = resolver;
        _setup = definition.PageSetup;
        _offset = offset;
        _context = new ReportExpressionContext(culture: source.Culture) { TotalPages = total, CancellationToken = token };
        foreach (var key in source.ParametersStore.Keys)
            _context.ParametersStore.Set(key, source.ParametersStore[key]);
        if (storage is not null)
            _storage = new PreparedReport(definition.Name, storage, compress: true);
    }

    internal Action<RenderedPage>? SelectSink(Action<RenderedPage>? sink) => _storage is null ? sink : _storage.Append;

    internal PageSetup Resolve(int number, int depth, bool last)
    {
        if (_storage is not null)
        {
            _depths.Add(depth);
            return _setup with { Watermark = null, Form = null };
        }
        _context.PageNumber = number + _offset;
        return _setup with { Form = _resolver.ResolveForm(_context), Watermark = _resolver.Resolve(_context, depth, last) };
    }

    internal List<RenderedPage>? Replay(Action<RenderedPage>? sink, CancellationToken token)
    {
        if (_storage is null) return null;
        var pages = new List<RenderedPage>();
        _context.TotalPages = _storage.PageCount;
        for (int i = 0; i < _context.TotalPages; i++)
        {
            var page = _storage.GetPage(i, token);
            _context.PageNumber = page.PageNumber;
            var mark = _resolver.Resolve(_context, _depths[i]);
            var completed = page with { PageSetup = PageColors.Freeze(_setup with { Form = _resolver.ResolveForm(_context), Watermark = mark }) };
            if (sink is null) pages.Add(completed);
            else sink(completed);
        }
        return pages;
    }

    public void Dispose() => _storage?.Dispose();
}
