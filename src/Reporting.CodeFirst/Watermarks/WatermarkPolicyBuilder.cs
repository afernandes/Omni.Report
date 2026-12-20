using Reporting.Common;
using Reporting.Paper;

namespace Reporting.CodeFirst;

/// <summary>Builds a report-local catalog and ordered page rules.</summary>
public sealed class WatermarkPolicyBuilder
{
    private readonly List<NamedWatermark> _marks = [];
    private readonly List<WatermarkRule> _rules = [];
    private readonly Dictionary<string, string> _groups = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, WatermarkImage> _images = new(StringComparer.OrdinalIgnoreCase);
    private string? _default;

    /// <summary>Registers an appearance with optional activation, text and image bindings.</summary>
    public WatermarkPolicyBuilder Add(NamedWatermark mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        _marks.Add(mark);
        return this;
    }

    /// <summary>Registers a fixed appearance.</summary>
    public WatermarkPolicyBuilder Add(string name, PageWatermark appearance) => Add(new NamedWatermark(name, appearance));

    /// <summary>Registers a local image available to image key expressions.</summary>
    public WatermarkPolicyBuilder Image(string key, WatermarkImage image)
    {
        _images.Add(key, image);
        return this;
    }

    /// <summary>Sets the named fallback for pages without a matching override.</summary>
    public WatermarkPolicyBuilder Default(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _default = name;
        return this;
    }

    /// <summary>Sets the decoration for pages owned by a group.</summary>
    public WatermarkPolicyBuilder ForGroup(string group, string name)
    {
        _groups.Add(group, name);
        return this;
    }

    /// <summary>Adds a rule. The first matching rule wins.</summary>
    public WatermarkPolicyBuilder Apply(string name, WatermarkPages pages, string? condition = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _rules.Add(new WatermarkRule(pages, name, condition));
        return this;
    }

    /// <summary>Suppresses the decoration, including any fallback.</summary>
    public WatermarkPolicyBuilder Suppress(WatermarkPages pages, string? condition = null)
    {
        _rules.Add(new WatermarkRule(pages, null, condition));
        return this;
    }

    internal WatermarkPolicy Build() => new()
    {
        Marks = new(_marks),
        Rules = new(_rules),
        Groups = new(_groups),
        Images = new(_images),
        DefaultName = _default
    };
}
