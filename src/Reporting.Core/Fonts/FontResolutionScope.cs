namespace Reporting.Fonts;

internal sealed class FontResolutionScope(AsyncLocal<IReportFontResolver?> local) : IDisposable
{
    private readonly IReportFontResolver? _previous = local.Value;
    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        local.Value = _previous;
        _disposed = true;
    }
}
