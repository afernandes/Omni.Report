namespace Reporting.Layout;

/// <summary>A read-only page selection that holds its storage until the caller disposes it.</summary>
public interface IRenderedPageReader : IReadOnlyList<RenderedPage>, IDisposable
{
}
