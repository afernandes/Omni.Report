using Reporting.Styling;

namespace Reporting.Layout.Internal;

/// <summary>Reuses immutable declarations within one renderer. Never caches rule outcomes or row values.</summary>
internal sealed class StyleCompositionCache
{
    private const int Capacity = 128;
    private readonly Dictionary<Style, Dictionary<Style, Style>> _pairs = new(ReferenceEqualityComparer.Instance);
    private int _count;

    public Style Merge(Style basis, Style overlay)
    {
        _pairs.TryGetValue(basis, out var overlays);
        if (overlays is not null && overlays.TryGetValue(overlay, out var result))
        {
            return result;
        }
        result = StyleResolver.Merge(basis, overlay);
        if (_count < Capacity)
        {
            if (overlays is null)
            {
                overlays = new(ReferenceEqualityComparer.Instance);
                _pairs.Add(basis, overlays);
            }
            overlays.Add(overlay, result);
            _count++;
        }
        return result;
    }
}
