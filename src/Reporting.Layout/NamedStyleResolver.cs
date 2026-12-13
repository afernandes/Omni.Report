using Reporting.Styling;

namespace Reporting.Layout;

/// <summary>Resolves named style chains for authoring without running conditional expressions.</summary>
public sealed class NamedStyleResolver(IReadOnlyDictionary<string, Style> styles)
{
    private readonly IReadOnlyDictionary<string, Style> _resolved = Internal.StyleResolver.FlattenNamedStyles(styles);

    /// <summary>Applies the same inheritance rules as report pagination.</summary>
    public Style Resolve(Style style) => Internal.StyleResolver.WithNamedBase(style, _resolved);
}
