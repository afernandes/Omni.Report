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

/// <summary>A new element with an UNSUPPORTED member shape (a dictionary). The generic path must reject it
/// loudly rather than silently drop the data — EquatableDictionary's members are all get-only, which would
/// otherwise pass the "record" branch vacuously.</summary>
public sealed record ProbeDictElement : ReportElement
{
    public EquatableDictionary<string, string> Meta { get; init; } = EquatableDictionary<string, string>.Empty;
}
