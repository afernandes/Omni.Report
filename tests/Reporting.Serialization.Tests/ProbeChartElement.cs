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

/// <summary>A test-only element with collections (of scalar and of a positional record) and a nested
/// nullable record — exercises the recursive value (de)serialization, also with zero switch edits.</summary>
public sealed record ProbeChartElement : ReportElement
{
    public required string Title { get; init; }
    public EquatableArray<ProbeBand> Bands { get; init; } = EquatableArray<ProbeBand>.Empty;
    public ProbeBand? Highlight { get; init; }
    public EquatableArray<string> Tags { get; init; } = EquatableArray<string>.Empty;
}
