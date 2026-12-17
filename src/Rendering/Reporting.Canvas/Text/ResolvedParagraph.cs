using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering;

/// <summary>Resolved content and paragraph spacing in physical units.</summary>
public sealed record ResolvedParagraph(IReadOnlyList<InlineText> Runs,
    HorizontalAlignment HorizontalAlignment,
    Unit FirstLineIndent = default,
    Unit SpaceBefore = default,
    Unit SpaceAfter = default,
    Unit LineSpacing = default,
    string? ListMarker = null);
