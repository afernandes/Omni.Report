using Reporting.Common;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Elements;

/// <summary>A paragraph of inline values. A null alignment inherits the text box alignment.</summary>
public sealed record TextParagraph(
    EquatableArray<TextRun> Runs,
    HorizontalAlignment? HorizontalAlignment = null,
    Unit FirstLineIndent = default,
    Unit SpaceBefore = default,
    Unit SpaceAfter = default,
    Unit LineSpacing = default,
    string? ListMarker = null);
