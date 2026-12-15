using FluentAssertions;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Serialization.Tests;

/// <summary>
/// A test-only element that is NOT wired into any of the serializer switches. It exercises the
/// convention-based auto-wiring fallback: a new all-scalar <see cref="ReportElement"/> must round-trip
/// through both repx and repjson with zero switch edits — that's the whole point of the registry.
/// (See docs/serialization-auto-wiring-design.md.)
/// </summary>
public sealed record ProbeElement : ReportElement
{
    public required string Caption { get; init; }
    public int Count { get; init; }
    public bool Flag { get; init; }
    public double Ratio { get; init; }
    public Unit Inset { get; init; }
    public Color? Tint { get; init; }
    public HorizontalAlignment Align { get; init; }
}
